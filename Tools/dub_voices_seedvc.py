"""
Tomorrow's Crime — Zero-Shot Real Human Voice-Actor Dubbing Tool (Seed-VC)
==========================================================================
Converts every full spoken dialogue clip (167 English + 168 Persian = 335 clips)
in Resources/Audio/Voices/ and Resources/Audio/Voices_FA/ into the distinct
timbres of 14 acclaimed Public Domain (CC0) human voice-actor reference samples
via Seed-VC (whisper-small + DiT + CAMPPlus + BigVGAN 22kHz) on CUDA fp16.

Usage:
    python Tools/dub_voices_seedvc.py --smoke-test --ref-dir <refs> --en-src <bak_en> --fa-src <bak_fa> --work-dir <scratch>
    python Tools/dub_voices_seedvc.py --ref-dir <refs> --en-src <bak_en> --fa-src <bak_fa> --en-out <unity_en> --fa-out <unity_fa> --work-dir <scratch> --resume
"""

import argparse
import json
import os
import shutil
import subprocess
import sys
import time
from pathlib import Path
from types import SimpleNamespace

import lameenc
import librosa
import numpy as np
import soundfile as sf
import torch
import torchaudio
import imageio_ffmpeg


def get_ffmpeg_exe() -> str:
    return imageio_ffmpeg.get_ffmpeg_exe()


def load_audio_mono(path: Path, target_sr: int) -> np.ndarray:
    """Decode any audio format (mp3, flac, wav, ogg) cleanly to mono float32 via ffmpeg or soundfile."""
    try:
        data, sr = sf.read(str(path), dtype="float32", always_2d=False)
        if data.ndim > 1:
            data = data.mean(axis=1)
        if sr != target_sr:
            data = librosa.resample(data, orig_sr=sr, target_sr=target_sr)
        return data.astype(np.float32)
    except Exception:
        pass

    ffmpeg = get_ffmpeg_exe()
    cmd = [
        ffmpeg, "-y", "-i", str(path),
        "-f", "f32le", "-acodec", "pcm_f32le",
        "-ac", "1", "-ar", str(target_sr),
        "-"
    ]
    proc = subprocess.run(cmd, stdout=subprocess.PIPE, stderr=subprocess.DEVNULL, check=True)
    return np.frombuffer(proc.stdout, dtype=np.float32).copy()


def encode_mp3_atomic(wave: np.ndarray, sr: int, out_path: Path, bitrate_kbps: int = 128) -> None:
    """Gently peak-normalize to -1.5 dBFS, resample to 44.1kHz mono, encode clean MP3 atomically."""
    out_path.parent.mkdir(parents=True, exist_ok=True)
    wave = np.nan_to_num(wave.astype(np.float32), nan=0.0, posinf=0.0, neginf=0.0)
    peak = float(np.max(np.abs(wave))) if wave.size > 0 else 0.0
    if peak > 1e-5:
        target_peak = 10.0 ** (-1.5 / 20.0)  # ~0.841
        wave = wave * (target_peak / peak)
    wave = np.clip(wave, -1.0, 1.0)

    out_sr = 44100
    if sr != out_sr:
        wave = librosa.resample(wave, orig_sr=sr, target_sr=out_sr)

    pcm16 = (wave * 32767.0).astype(np.int16)
    encoder = lameenc.Encoder()
    encoder.set_bit_rate(bitrate_kbps)
    encoder.set_in_sample_rate(out_sr)
    encoder.set_channels(1)
    encoder.set_quality(2)  # High quality
    mp3_bytes = encoder.encode(pcm16.tobytes()) + encoder.flush()

    tmp_path = out_path.with_suffix(".mp3.tmp")
    with open(tmp_path, "wb") as f:
        f.write(mp3_bytes)
    os.replace(tmp_path, out_path)


def parse_npc_id(filename: str) -> str:
    stem = Path(filename).stem
    idx = stem.rfind("_")
    return stem[:idx] if idx > 0 else stem


def find_ref_file(ref_dir: Path, npc_id: str) -> Path:
    for ext in (".flac", ".wav", ".ogg", ".mp3"):
        p = ref_dir / f"{npc_id}{ext}"
        if p.exists():
            return p
    # Fallback by gender hint
    female_ids = {
        "npc_receptionist_celeste", "npc_maid_clara",
        "npc_madame_valerie", "npc_journalist_monroe"
    }
    fallback_id = "npc_madame_valerie" if npc_id in female_ids else "npc_concierge_pierre"
    for ext in (".flac", ".wav", ".ogg", ".mp3"):
        p = ref_dir / f"{fallback_id}{ext}"
        if p.exists():
            return p
    raise FileNotFoundError(f"No reference voice found for {npc_id} in {ref_dir}")


def compute_stats(wave: np.ndarray, sr: int) -> dict:
    dur = float(wave.size) / float(sr) if sr > 0 else 0.0
    rms = float(np.sqrt(np.mean(wave.astype(np.float64) ** 2))) if wave.size > 0 else 0.0
    peak = float(np.max(np.abs(wave))) if wave.size > 0 else 0.0
    return {"duration": dur, "rms": rms, "peak": peak}


def prepare_target_features(ref_path: Path, sr: int, device, semantic_fn, mel_fn, campplus_model, model):
    ref_wave = load_audio_mono(ref_path, sr)
    # Trim gently to max 12 seconds of clean speech (Seed-VC ideal reference length, low VRAM!)
    max_ref_samples = sr * 12
    if ref_wave.size > max_ref_samples:
        ref_wave = ref_wave[:max_ref_samples]
    ref_t = torch.from_numpy(ref_wave).unsqueeze(0).to(device)
    ref_16k = torchaudio.functional.resample(ref_t, sr, 16000)

    with torch.no_grad():
        s_ori = semantic_fn(ref_16k)
        mel2 = mel_fn(ref_t.float())
        target2_lengths = torch.LongTensor([mel2.size(2)]).to(device)
        feat2 = torchaudio.compliance.kaldi.fbank(
            ref_16k, num_mel_bins=80, dither=0, sample_frequency=16000
        )
        feat2 = feat2 - feat2.mean(dim=0, keepdim=True)
        style2 = campplus_model(feat2.unsqueeze(0))
        prompt_condition, _, _, _, _ = model.length_regulator(
            s_ori, ylens=target2_lengths, n_quantizers=3, f0=None
        )
    return {
        "mel2": mel2,
        "style2": style2,
        "prompt_condition": prompt_condition,
    }


def convert_single_clip(
    src_path: Path,
    target_feats: dict,
    sr: int,
    hop_length: int,
    device,
    model,
    semantic_fn,
    vocoder_fn,
    mel_fn,
    diffusion_steps: int,
    cfg_rate: float,
    fp16: bool,
) -> tuple[np.ndarray, float]:
    """Convert one dialogue clip (chunked safely at 20s max for 4GB VRAM) and return (wave, orig_dur)."""
    src_wave = load_audio_mono(src_path, sr)
    orig_dur = float(src_wave.size) / float(sr)

    # Chunk very long clips safely so Whisper & DiT attention never exceed 4GB VRAM
    max_chunk_sec = 18.0
    max_chunk_samples = int(max_chunk_sec * sr)
    overlap_frames = 16
    overlap_wave_len = overlap_frames * hop_length

    mel2 = target_feats["mel2"]
    style2 = target_feats["style2"]
    prompt_condition = target_feats["prompt_condition"]
    prompt_len = mel2.size(-1)

    # Compute source chunks with small overlap
    chunks = []
    pos = 0
    while pos < src_wave.size:
        end = min(src_wave.size, pos + max_chunk_samples)
        chunks.append(src_wave[pos:end])
        if end >= src_wave.size:
            break
        pos = end - overlap_wave_len

    out_parts = []
    prev_tail = None
    for idx, ch in enumerate(chunks):
        is_last = idx == len(chunks) - 1
        ch_t = torch.from_numpy(ch).unsqueeze(0).to(device)
        ch_16k = torchaudio.functional.resample(ch_t, sr, 16000)

        with torch.no_grad():
            s_alt = semantic_fn(ch_16k)
            mel_src = mel_fn(ch_t.float())
            target_len = torch.LongTensor([mel_src.size(2)]).to(device)
            cond, _, _, _, _ = model.length_regulator(
                s_alt, ylens=target_len, n_quantizers=3, f0=None
            )
            cat_cond = torch.cat([prompt_condition, cond], dim=1)
            dtype = torch.float16 if (fp16 and device.type == "cuda") else torch.float32
            with torch.autocast(device_type=device.type, dtype=dtype):
                vc_target = model.cfm.inference(
                    cat_cond,
                    torch.LongTensor([cat_cond.size(1)]).to(device),
                    mel2,
                    style2,
                    None,
                    diffusion_steps,
                    inference_cfg_rate=cfg_rate,
                )
                vc_target = vc_target[:, :, prompt_len:]
            vc_wave = vocoder_fn(vc_target.float()).squeeze().detach().cpu().numpy()

        if vc_wave.ndim > 1:
            vc_wave = vc_wave.reshape(-1)

        if prev_tail is None:
            if is_last:
                out_parts.append(vc_wave)
            else:
                out_parts.append(vc_wave[:-overlap_wave_len])
                prev_tail = vc_wave[-overlap_wave_len:]
        else:
            ov = min(overlap_wave_len, prev_tail.size, vc_wave.size)
            fade_out = np.cos(np.linspace(0, np.pi / 2, ov, dtype=np.float32)) ** 2
            fade_in = np.cos(np.linspace(np.pi / 2, 0, ov, dtype=np.float32)) ** 2
            blended = prev_tail[-ov:] * fade_out + vc_wave[:ov] * fade_in
            rest = vc_wave[ov:]
            if is_last:
                out_parts.append(np.concatenate([blended, rest]))
            else:
                combined = np.concatenate([blended, rest])
                out_parts.append(combined[:-overlap_wave_len])
                prev_tail = combined[-overlap_wave_len:]

    full_wave = np.concatenate(out_parts) if len(out_parts) > 1 else out_parts[0]
    return full_wave.astype(np.float32), orig_dur


def main() -> int:
    parser = argparse.ArgumentParser(description="Dub Tomorrow's Crime EN+FA dialogues with Seed-VC")
    parser.add_argument("--ref-dir", required=True, type=Path)
    parser.add_argument("--en-src", required=True, type=Path)
    parser.add_argument("--fa-src", required=True, type=Path)
    parser.add_argument("--en-out", type=Path, default=None)
    parser.add_argument("--fa-out", type=Path, default=None)
    parser.add_argument("--work-dir", required=True, type=Path)
    parser.add_argument("--diffusion-steps", type=int, default=20)
    parser.add_argument("--cfg-rate", type=float, default=0.7)
    parser.add_argument("--whisper-dir", type=Path, default=None, help="Optional local openai/whisper-small folder")
    parser.add_argument("--smoke-test", action="store_true")
    parser.add_argument("--resume", action="store_true")
    args = parser.parse_args()

    args.work_dir.mkdir(parents=True, exist_ok=True)
    # Keep HF hub cache inside work-dir (outside git repo) and disable flaky hf_xet backend
    os.chdir(str(args.work_dir))
    hf_cache = args.work_dir / "hf_cache"
    os.environ["HF_HOME"] = str(hf_cache)
    os.environ["HF_HUB_CACHE"] = str(hf_cache / "hub")
    os.environ["HF_HUB_DISABLE_XET"] = "1"

    # Put bundled ffmpeg dir on PATH for any sub-tools
    ffmpeg_dir = str(Path(get_ffmpeg_exe()).parent)
    os.environ["PATH"] = ffmpeg_dir + os.pathsep + os.environ.get("PATH", "")

    # Compatibility shim: huggingface_hub >= 1.x/2.x omits legacy proxies/resume_download kwargs
    # expected by Seed-VC's bundled BigVGAN._from_pretrained signature.
    from seed_vc.modules.bigvgan import bigvgan as _bigvgan_mod
    _orig_from_pretrained = _bigvgan_mod.BigVGAN._from_pretrained.__func__

    @classmethod
    def _compat_from_pretrained(cls, *a, **kw):
        kw.setdefault("proxies", None)
        kw.setdefault("resume_download", False)
        return _orig_from_pretrained(cls, *a, **kw)

    _bigvgan_mod.BigVGAN._from_pretrained = _compat_from_pretrained

    # Optional local Whisper directory override (bypasses HuggingFace network downloads completely)
    if args.whisper_dir is not None and (args.whisper_dir / "model.safetensors").exists():
        import transformers
        _local_w = str(args.whisper_dir.resolve())
        _orig_whisper_fp = transformers.WhisperModel.from_pretrained.__func__
        _orig_fe_fp = transformers.AutoFeatureExtractor.from_pretrained.__func__

        @classmethod
        def _local_whisper_fp(cls, pretrained_model_name_or_path, *a, **kw):
            if "whisper-small" in str(pretrained_model_name_or_path):
                kw["local_files_only"] = True
                return _orig_whisper_fp(cls, _local_w, *a, **kw)
            return _orig_whisper_fp(cls, pretrained_model_name_or_path, *a, **kw)

        @classmethod
        def _local_fe_fp(cls, pretrained_model_name_or_path, *a, **kw):
            if "whisper-small" in str(pretrained_model_name_or_path):
                kw["local_files_only"] = True
                return _orig_fe_fp(cls, _local_w, *a, **kw)
            return _orig_fe_fp(cls, pretrained_model_name_or_path, *a, **kw)

        transformers.WhisperModel.from_pretrained = _local_whisper_fp
        transformers.AutoFeatureExtractor.from_pretrained = _local_fe_fp
        print(f"[SeedVC] Using local whisper-small dir: {_local_w}", flush=True)

    print(f"[SeedVC] Loading speech DiT model on CUDA={torch.cuda.is_available()}...", flush=True)
    from seed_vc.inference import load_models
    device = torch.device("cuda" if torch.cuda.is_available() else "cpu")
    model_args = SimpleNamespace(
        checkpoint=None,
        config=None,
        f0_condition=False,
        fp16=(device.type == "cuda"),
    )
    model, semantic_fn, _f0_fn, vocoder_fn, campplus_model, mel_fn, mel_fn_args = load_models(model_args)
    sr = int(mel_fn_args["sampling_rate"])
    hop_length = int(mel_fn_args["hop_size"])
    print(f"[SeedVC] Loaded model sr={sr}, hop={hop_length}, device={device}", flush=True)

    ref_cache: dict[str, dict] = {}

    def get_ref_feats(npc_id: str) -> dict:
        if npc_id not in ref_cache:
            ref_path = find_ref_file(args.ref_dir, npc_id)
            print(f"[SeedVC] Encoding reference actor for {npc_id}: {ref_path.name}", flush=True)
            ref_cache[npc_id] = prepare_target_features(
                ref_path, sr, device, semantic_fn, mel_fn, campplus_model, model
            )
            if device.type == "cuda":
                torch.cuda.empty_cache()
        return ref_cache[npc_id]

    if args.smoke_test:
        test_out = args.work_dir / "smoke_out"
        test_out.mkdir(parents=True, exist_ok=True)
        en_sample = sorted(args.en_src.glob("npc_lord_harrington_*.mp3"))[0]
        fa_sample = sorted(args.fa_src.glob("npc_madame_valerie_*.mp3"))[0]
        for label, src_p in [("EN", en_sample), ("FA", fa_sample)]:
            npc_id = parse_npc_id(src_p.name)
            t0 = time.time()
            feats = get_ref_feats(npc_id)
            wave, orig_dur = convert_single_clip(
                src_p, feats, sr, hop_length, device, model, semantic_fn, vocoder_fn, mel_fn,
                args.diffusion_steps, args.cfg_rate, fp16=(device.type == "cuda"),
            )
            out_p = test_out / f"smoke_{label}_{src_p.name}"
            encode_mp3_atomic(wave, sr, out_p)
            dt = time.time() - t0
            st = compute_stats(wave, sr)
            print(
                f"[SMOKE {label}] {src_p.name} -> {out_p.stat().st_size} bytes | "
                f"orig={orig_dur:.2f}s out={st['duration']:.2f}s | rms={st['rms']:.4f} peak={st['peak']:.4f} | {dt:.2f}s",
                flush=True,
            )
            if st["rms"] < 0.015:
                raise RuntimeError(f"Smoke test clip too quiet: rms={st['rms']}")
            if out_p.stat().st_size < 4000:
                raise RuntimeError(f"Smoke test mp3 too small: {out_p.stat().st_size}")
            if abs(st["duration"] - orig_dur) > max(0.5, orig_dur * 0.2):
                raise RuntimeError(f"Duration mismatch: orig={orig_dur:.2f}s vs out={st['duration']:.2f}s")
        print("[SMOKE TEST PASSED]", flush=True)
        return 0

    if args.en_out is None or args.fa_out is None:
        raise ValueError("--en-out and --fa-out are required for batch mode")

    manifest_path = args.work_dir / "dub_manifest.json"
    done_set: set[str] = set()
    if args.resume and manifest_path.exists():
        try:
            done_set = set(json.loads(manifest_path.read_text(encoding="utf-8")))
        except Exception:
            done_set = set()

    jobs: list[tuple[str, Path, Path]] = []
    for p in sorted(args.en_src.glob("*.mp3")):
        jobs.append(("EN", p, args.en_out / p.name))
    for p in sorted(args.fa_src.glob("*.mp3")):
        jobs.append(("FA", p, args.fa_out / p.name))

    total = len(jobs)
    t_start = time.time()
    converted = 0
    skipped = 0
    errors = 0

    print(f"[SeedVC] Starting batch dubbing: {total} clips (resume={len(done_set)} already done)", flush=True)
    for idx, (lang, src_p, out_p) in enumerate(jobs, start=1):
        key = f"{lang}:{src_p.name}"
        if key in done_set and out_p.exists() and out_p.stat().st_size > 4000:
            skipped += 1
            continue

        npc_id = parse_npc_id(src_p.name)
        try:
            feats = get_ref_feats(npc_id)
            wave, orig_dur = convert_single_clip(
                src_p, feats, sr, hop_length, device, model, semantic_fn, vocoder_fn, mel_fn,
                args.diffusion_steps, args.cfg_rate, fp16=(device.type == "cuda"),
            )
            st = compute_stats(wave, sr)
            if st["rms"] < 0.005:
                raise RuntimeError(f"Output RMS too low ({st['rms']:.5f})")
            encode_mp3_atomic(wave, sr, out_p)
            done_set.add(key)
            converted += 1

            if converted % 10 == 0 or idx == total or converted == 1:
                elapsed = time.time() - t_start
                rate = converted / max(elapsed, 0.001)
                remaining = total - idx
                eta = remaining / max(rate, 0.001)
                print(
                    f"[{idx}/{total}] {key} | dur={st['duration']:.2f}s rms={st['rms']:.3f} | "
                    f"done={converted} skip={skipped} err={errors} | {rate:.2f} clips/s ETA {eta/60:.1f}m",
                    flush=True,
                )
            if converted % 15 == 0:
                manifest_path.write_text(json.dumps(sorted(done_set)), encoding="utf-8")
                if device.type == "cuda":
                    torch.cuda.empty_cache()
        except Exception as exc:
            errors += 1
            print(f"[ERR {idx}/{total}] {key}: {exc}", flush=True)
            if device.type == "cuda":
                torch.cuda.empty_cache()

    manifest_path.write_text(json.dumps(sorted(done_set)), encoding="utf-8")
    elapsed_total = time.time() - t_start
    print(f"[SeedVC] COMPLETE: converted={converted}, skipped={skipped}, errors={errors}, elapsed={elapsed_total/60:.1f}m", flush=True)
    return 0 if errors == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
