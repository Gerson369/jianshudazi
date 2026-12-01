"""Separate moving top hardware from the approved character renders. Requires Pillow and NumPy."""
from pathlib import Path
import math
import numpy as np
from PIL import Image, ImageFilter

ART = Path(__file__).resolve().parents[1] / "docs" / "art"
SCALE = 2
DIAL_STEPS = 40
atlas = Image.new("RGBA", (1280 * SCALE, 730 * SCALE))

def box(x, y, w, h):
    return tuple(v * SCALE for v in (x, y, x + w, y + h))

def store(image, x, y):
    atlas.paste(image, (x * SCALE, y * SCALE))

def pixels(source, x, y, w, h):
    return source.crop(box(x, y, w, h))

def radio_parts(radio):
    top = pixels(radio, 0, 0, 640, 192)
    # Both pivots are above the radio case. Its original mounting collars cover the moving strips.
    top.paste((0, 0, 0, 0), box(158, 0, 308, 160))
    top.paste((0, 0, 0, 0), box(467, 0, 62, 155))
    store(top, 0, 0)
    for source_rect, target in [
        ((158, 88, 308, 72), (0, 194)), ((467, 8, 62, 64), (312, 194)),
        ((467, 68, 62, 30), (380, 194)), ((467, 93, 62, 65), (448, 194))
    ]:
        store(pixels(radio, *source_rect), *target)
    # Split the original ivory index from its orange face, leaving the existing reflection in place.
    face = np.asarray(pixels(radio, 456, 299, 11, 18)).copy()
    width = face.shape[1]
    blend = np.linspace(0, 1, width)[None, :, None]
    clean = np.round((1 - blend) * face[:, :1] + blend * face[:, -1:]).astype(np.uint8)
    yy, xx = np.indices(face.shape[:2])
    bx, by = 456 + (xx+.5)/SCALE, 299 + (yy+.5)/SCALE
    mark_region = (bx > 459.1) & (bx < 464.1) & (by > 301.6) & (by < 315.2)
    clean[:, :, 3] = np.where(mark_region, 255, 0)
    store(Image.fromarray(clean), 632, 194)
    original = face.astype(float)
    difference = np.max(abs(original[:, :, :3] - clean[:, :, :3]), axis=2)
    strength = np.clip((difference - 1) / 12, 0, 1)
    face[:, :, 3] = np.round(255 * strength * mark_region)
    store(Image.fromarray(face), 650, 194)

def shutter_parts(camera):
    top = pixels(camera, 0, 0, 640, 192)
    cap = np.asarray(pixels(camera, 85, 96, 108, 65)).copy()
    rgb = cap[:, :, :3].astype(float)
    orange = (rgb[:, :, 0] - rgb[:, :, 1] > 55) & (rgb[:, :, 1] - rgb[:, :, 2] > 32)
    orange &= cap[:, :, 3] > 24
    mask = np.zeros_like(orange)
    for x in range(cap.shape[1]):
        # Only columns confirmed on the button itself can include the edge above its metal seat.
        if not orange[:38 * SCALE, x].any():
            continue
        rows = np.where(orange[:54 * SCALE, x])[0]
        mask[:rows[-1] + 1, x] = True
    # The original contact shadow softens the lower edge as the cap enters the fixed seat.
    matte = Image.fromarray(np.uint8(mask) * 255).filter(ImageFilter.GaussianBlur(.85*SCALE))
    softness = np.asarray(matte, dtype=float) / 255
    softness[:40*SCALE] = mask[:40*SCALE]
    cap_alpha = cap[:, :, 3].astype(float)
    top_pixels = np.asarray(top).copy()
    top_region = top_pixels[96*SCALE:161*SCALE, 85*SCALE:193*SCALE, 3]
    top_region[:] = np.round(cap_alpha * (1-softness))
    top = Image.fromarray(top_pixels)
    cap[:, :, 3] = np.where(mask | (softness > .001), cap_alpha, 0)
    store(Image.fromarray(cap), 520, 194)
    store(top, 640, 0)

def bilinear(rgb, x, y):
    x = np.clip(x, 0, rgb.shape[1] - 1.01)
    y = np.clip(y, 0, rgb.shape[0] - 1.01)
    ix, iy = x.astype(int), y.astype(int)
    fx, fy = (x - ix)[:, :, None], (y - iy)[:, :, None]
    return ((1-fy) * ((1-fx)*rgb[iy,ix] + fx*rgb[iy,ix+1]) +
            fy * ((1-fx)*rgb[iy+1,ix] + fx*rgb[iy+1,ix+1]))

def radio_dial_parts(radio):
    tile = pixels(radio, 423, 280, 77, 80)
    rgb = np.asarray(tile, dtype=float)[:, :, :3]
    base = np.asarray(tile.convert('RGB').filter(ImageFilter.GaussianBlur(3*SCALE)), dtype=float)
    detail = rgb - base
    y,x = np.indices(rgb.shape[:2], dtype=float)
    cx,cy = 461.4,319.5
    nx,ny = (423+(x+.5)/SCALE-cx)/30.6,(280+(y+.5)/SCALE-cy)/32.0
    radius = np.hypot(nx,ny)
    weight = np.clip((radius-.71)/.07,0,1)*np.clip((1.01-radius)/.065,0,1)
    for i in range(DIAL_STEPS+1):
        theta=math.radians((i/DIAL_STEPS*2-1)*64)
        cosine,sine=math.cos(theta),math.sin(theta)
        sx=(cx-423+30.6*(cosine*nx+sine*ny))*SCALE-.5
        sy=(cy-280+32.0*(cosine*ny-sine*nx))*SCALE-.5
        frame = np.zeros((tile.height,tile.width,4),np.uint8)
        frame[:,:,:3]=np.round(np.clip(rgb+weight[:,:,None]*(bilinear(detail,sx,sy)-detail),0,255))
        frame[:,:,3]=np.where(weight>0,255,0)
        store(Image.fromarray(frame),i%16*79,488+i//16*81)

def dial_parts(camera):
    # Move the photographed knurling around a cylinder. Its broad fixed lighting stays on the case.
    tile = pixels(camera, 444, 100, 110, 54)
    rgb = np.asarray(tile, dtype=float)[:, :, :3]
    y, x = np.indices(rgb.shape[:2], dtype=float)
    body_x, body_y = 444+(x+.5)/SCALE, 100+(y+.5)/SCALE
    center, radius = 498.4, 48.2
    angle = np.arcsin(np.clip((body_x-center)/radius, -1, 1))
    front = np.cos(angle)
    top, bottom = 114.5 + 13.7*front, 139.2 + 11.4*front
    height_fraction = (body_y-top)/(bottom-top)
    weight = np.clip(np.minimum.reduce([radius-abs(body_x-center), body_y-top, bottom-body_y])/1.4, 0, 1)[:, :, None]
    padded = np.pad(rgb, ((0,0),(9,9),(0,0)), mode='edge')
    blur = sum(padded[:, i:i+rgb.shape[1]] for i in range(19)) / 19
    detail = rgb-blur
    opaque = np.asarray(tile)[:, :, 3] > 242
    for i in range(DIAL_STEPS + 1):
        turns = math.radians((i / DIAL_STEPS * 2 - 1) * 56)
        # The 34 repeating ridges can use the adjacent tooth, avoiding texture samples from the far rim.
        period = 2*math.pi/34
        shift = (turns + period/2) % period - period/2
        sample_angle = np.arcsin(np.sin(angle - shift))
        sample_front = np.cos(sample_angle)
        sx = (center + radius*np.sin(sample_angle)-444)*SCALE-.5
        source_top, source_bottom = 114.5+13.7*sample_front, 139.2+11.4*sample_front
        sy = (source_top + height_fraction*(source_bottom-source_top)-100)*SCALE-.5
        result = np.zeros((tile.height, tile.width, 4), np.uint8)
        luminance = np.clip((bilinear(detail,sx,sy)-detail) @ np.array([.299,.587,.114]), -46, 46)
        envelope = np.clip((front-.25)/.32,0,1) * np.clip(np.minimum(height_fraction,1-height_fraction)/.14,0,1)
        result[:, :, :3] = np.clip(np.round(rgb + weight*(luminance*envelope)[:,:,None]), 0, 255)
        # Composite the whole index track so adjacent fractional frames clear each other's mark.
        track = ((body_x-center)/38)**2 + ((body_y-114.6)/9.1)**2 < 1.05
        result[:, :, 3] = np.where(opaque & ((weight[:, :, 0] > 0) | track), 255, 0)
        aim = turns + .48
        vx,vy = math.sin(aim), .215*math.cos(aim)
        along = np.clip(((body_x-center)*vx + (body_y-114.6)*vy)/(vx*vx+vy*vy),18,35)
        distance = np.hypot(body_x-center-vx*along, body_y-114.6-vy*along)
        engraving = np.clip((1.52-distance)/.85,0,1)[:, :, None]
        result[:,:, :3] = np.round(np.clip(result[:,:, :3].astype(float) - 72*engraving, 0,255))
        layer=Image.fromarray(result)
        store(layer, i % 11 * 112, 266 + i // 11 * 55)

if __name__ == '__main__':
    radio, camera = [Image.open(ART/(skin+'.png')).convert('RGBA').resize((1280,1280), Image.Resampling.LANCZOS)
                     for skin in ('radio','camera')]
    radio_parts(radio)
    shutter_parts(camera)
    dial_parts(camera)
    radio_dial_parts(radio)
    destination = ART/'mechanical-body-parts.png'
    atlas.save(destination,optimize=True)
    print(destination, atlas.size, destination.stat().st_size)

