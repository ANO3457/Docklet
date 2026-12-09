"""Joins the frames from `Docklet.exe --gifframes <dir>` into small looping GIFs for the README.

Usage: python tools/make-gifs.py <frames-dir> <out-dir>
Each sub-folder of <frames-dir> (numbered PNGs) becomes <out-dir>/<name>.gif on a soft gradient background.
"""
import sys
from pathlib import Path

from PIL import Image

WIDTH = 720       # final GIF width in pixels
PAD = 28          # space around the dock
FRAME_MS = 40     # 25 frames a second, as recorded


def background(size):
    w, h = size
    top, bottom = (30, 32, 54), (88, 52, 112)
    bg = Image.new("RGB", size)
    px = bg.load()
    for y in range(h):
        for x in range(w):
            t = min(1.0, (y / h) * 0.7 + (x / w) * 0.3)
            px[x, y] = tuple(int(a + (b - a) * t) for a, b in zip(top, bottom))
    return bg


def make(folder: Path, out: Path):
    frames = sorted(folder.glob("*.png"))
    if not frames:
        return
    images = [Image.open(f).convert("RGBA") for f in frames]
    # One crop box for the whole clip: everything any frame draws, plus padding.
    box = None
    for im in images:
        b = im.getchannel("A").point(lambda a: 255 if a > 8 else 0).getbbox()
        if b:
            box = b if box is None else (min(box[0], b[0]), min(box[1], b[1]), max(box[2], b[2]), max(box[3], b[3]))
    if box is None:
        return
    cw, ch = box[2] - box[0] + PAD * 2, box[3] - box[1] + PAD * 2
    bg = background((cw, ch))
    scale = min(1.0, WIDTH / cw)
    size = (round(cw * scale), round(ch * scale))
    out_frames = []
    for im in images:
        canvas = bg.copy()
        canvas.paste(im.crop(box), (PAD, PAD), im.crop(box))
        if scale < 1.0:
            canvas = canvas.resize(size, Image.LANCZOS)
        out_frames.append(canvas)
    # A shared palette keeps colors from flickering between frames.
    palette_src = out_frames[len(out_frames) // 2].quantize(colors=255, method=Image.MEDIANCUT)
    gif_frames = [f.quantize(palette=palette_src, dither=Image.FLOYDSTEINBERG) for f in out_frames]
    gif_frames[0].save(out, save_all=True, append_images=gif_frames[1:], duration=FRAME_MS, loop=0, optimize=True, disposal=1)
    print(f"{out.name}: {len(gif_frames)} frames, {size[0]}x{size[1]}, {out.stat().st_size // 1024} KB")


def main():
    src, dst = Path(sys.argv[1]), Path(sys.argv[2])
    dst.mkdir(parents=True, exist_ok=True)
    for folder in sorted(p for p in src.iterdir() if p.is_dir()):
        make(folder, dst / f"{folder.name}.gif")


if __name__ == "__main__":
    main()
