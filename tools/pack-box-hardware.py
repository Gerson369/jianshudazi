"""Pack native samples. Contact shadows are lossless, alpha is always lossless."""
import hashlib
import io
import json
import sys
import zlib
from pathlib import Path
from struct import pack
from tempfile import NamedTemporaryFile

import numpy as np
from PIL import Image


def rgba(path):
    with Image.open(path) as image:
        return np.array(image.convert("RGBA"), dtype=np.uint8)


def premultiplied_bgra(source):
    pixels = source[:, :, [2, 1, 0, 3]].copy()
    pixels[:, :, :3] = (pixels[:, :, :3].astype(np.uint16) * pixels[:, :, 3:4] + 127) // 255
    return pixels


def deflate(data):
    compressor = zlib.compressobj(8, zlib.DEFLATED, -15)
    return compressor.compress(data) + compressor.flush()


def write_blob(stream, data):
    stream.write(pack("<i", len(data)))
    stream.write(data)


def constant_blocks(changed):
    # Unchanged pixels come from the exact base layer. Skip encoding their
    # texture on every frame, keeping one JPEG block of padding at boundaries.
    height, width = changed.shape
    padded = np.pad(changed, ((0, -height % 16), (0, -width % 16)))
    blocks = padded.reshape(padded.shape[0] // 16, 16, padded.shape[1] // 16, 16).any(axis=(1, 3))
    margin = np.pad(blocks, 1)
    keep = np.zeros_like(blocks)
    for dy in range(3):
        for dx in range(3):
            keep |= margin[dy:dy+blocks.shape[0], dx:dx+blocks.shape[1]]
    return ~keep.repeat(16, axis=0).repeat(16, axis=1)[:height, :width]


def photograph(pixels, constant):
    # Extend the pigment into transparent texels to keep JPEG chroma from
    # introducing dark fringes around transparent silhouettes.
    color = pixels[:, :, :3].copy()
    valid = pixels[:, :, 3] > 45
    height, width = valid.shape
    for _ in range(3):
        padded = np.pad(valid, 1)
        colors = np.pad(color, ((1, 1), (1, 1), (0, 0)), mode="edge")
        neighbours = np.zeros(valid.shape, dtype=np.uint16)
        mixed = np.zeros(color.shape, dtype=np.uint16)
        for dy, dx in [(1, 0), (0, 1), (1, 2), (2, 1)]:
            region = np.s_[dy:dy+height, dx:dx+width]
            good = padded[region]
            neighbours += good
            mixed += colors[region] * good[:, :, None]
        filled = (~valid) & (neighbours > 0)
        color[filled] = mixed[filled] // neighbours[filled, None]
        valid |= filled
    color[constant] = 128
    jpeg = io.BytesIO()
    Image.fromarray(color).save(jpeg, "JPEG", quality=94, subsampling=1, optimize=True)
    return jpeg.getvalue()


def write_track(stream, track, folder):
    x, y, width, height = track["rect"]
    paths = [folder / f"{track['name']}-{i:03}.png" for i in range(track["steps"] + 1)]
    reference = premultiplied_bgra(rgba(paths[0]))
    ordered = reference.astype(np.int16)
    changed = np.zeros((height, width), dtype=bool)
    for path in paths[1:]:
        difference = premultiplied_bgra(rgba(path)).astype(np.int16) - ordered
        changed |= np.any(np.abs(difference) > 1, axis=2)

    photo = not track.get("exact", False)
    constant = constant_blocks(changed) if photo else None
    stream.write(pack("<6i", x, y, width, height, len(paths), int(photo)))
    write_blob(stream, deflate(reference.tobytes()))
    write_blob(stream, deflate(changed.astype(np.uint8).tobytes()))
    for path in paths[1:]:
        pixels = rgba(path)
        if photo:
            write_blob(stream, photograph(pixels, constant))
            write_blob(stream, deflate(pixels[:, :, 3].tobytes()))
        else:
            # Modular differences retain the original bytes at every sample.
            write_blob(stream, deflate((premultiplied_bgra(pixels) - reference).tobytes()))


def build(folder, output):
    manifest = json.loads((folder / "manifest.json").read_text(encoding="utf8"))
    revision = bytes.fromhex(manifest["revision"])
    if len(revision) != 32:
        raise ValueError("Expected the SHA-256 of the source renderer.")
    with NamedTemporaryFile(dir=output.parent, suffix=".tmp", delete=False) as stream:
        staged = Path(stream.name)
    try:
        with staged.open("wb") as stream:
            stream.write(b"KBX4" + revision)
            stream.write(pack("<i", len(manifest["limits"])))
            for low, high in manifest["limits"]:
                stream.write(pack("<2f", low, high))
            for track in manifest["tracks"]:
                write_track(stream, track, folder)
        staged.replace(output)
    finally:
        staged.unlink(missing_ok=True)
    print(output.name, output.stat().st_size, hashlib.sha256(output.read_bytes()).hexdigest())


if __name__ == "__main__":
    build(Path(sys.argv[1]), Path(__file__).resolve().parents[1] / "src" / "box-hardware.bin")
