import array
import contextlib
import io
import json
import sys
import wave


def main():
    request = json.load(sys.stdin)
    sys.path.insert(0, request["library_directory"])
    engine = request["engine"]
    if engine == "silero":
        import torch

        torch.set_num_threads(4)
        model = torch.package.PackageImporter(request["model_path"]).load_pickle("tts_models", "model")
        model.to("cpu")
        with torch.inference_mode():
            audio = model.apply_tts(text=request["text"], speaker=request["voice"], sample_rate=24000)
        samples = (audio.detach().cpu().squeeze().clamp(-1, 1) * 32767).to(torch.int16).tolist()
        sample_rate = 24000
    elif engine == "kokoro":
        import numpy as np
        from kokoro_onnx import Kokoro

        model = Kokoro(request["model_path"], request["voices_path"])
        audio, sample_rate = model.create(request["text"], voice=request["voice"], speed=1.0, lang=request["language"])
        samples = (np.clip(audio, -1, 1) * 32767).astype("<i2").tolist()
    else:
        raise ValueError("unsupported engine")

    if not samples or len(samples) > 999978:
        raise ValueError("invalid audio length")

    output = io.BytesIO()
    with wave.open(output, "wb") as writer:
        writer.setnchannels(1)
        writer.setsampwidth(2)
        writer.setframerate(sample_rate)
        writer.writeframes(array.array("h", samples).tobytes())
    return output.getvalue()


if __name__ == "__main__":
    try:
        with contextlib.redirect_stdout(sys.stderr):
            result = main()
        sys.stdout.buffer.write(result)
    except (ImportError, FileNotFoundError):
        sys.exit(2)
    except Exception:
        sys.exit(1)


