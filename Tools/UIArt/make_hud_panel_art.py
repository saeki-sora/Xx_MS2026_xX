# HUD panels (2026-10-17): turns the team's HUD pictures in Tools/UIArt/HudSource/ into the sprites the HUD builder uses.
#  - CoreBar.png (tooth icon + navy-framed gradient bar with "100%" baked in) is split into
#    Hud_CoreTooth.png (icon), Hud_CoreFrame.png (navy frame, hole in the middle) and Hud_CoreFill.png (gradient only, the text removed)
#    so the bar can shrink and the percentage can be live text.
#  - PlayerFrame / PlayerGaugeBack / PlayerGaugeFill / OtherIcon are copied as they are (Hud_ prefix).
#  - Gray/ (2026-12-04, the team's grayscale pictures, tinted in the game with the player's colour by the MS2026/UI/OverlayTint shader):
#    HP_frame.png -> Hud_PlayerFrameGray.png (copied; character card and "1P" tag are empty, the HUD puts the face and the text on top),
#    skill_gage.png -> Hud_PlayerGaugeGray.png (cropped to the stripes) and Hud_PlayerGaugeSolid.png (same shape, flat grey = empty part). HP_sub_*.png (other players' rows) are kept but not used yet.
# Replace a picture in HudSource and run this again to reskin (needs Python + Pillow: pip install pillow).
import os, shutil
from PIL import Image, ImageChops, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "HudSource")
OUT = os.path.join(HERE, "..", "..", "Assets", "_Game", "UI", "Art", "Hud")

# CoreBar.png layout (640x163): tooth at the left, bar frame x 165..637, y 53..101 (navy, 7 px), inside x 172..630, y 60..94.
TOOTH_BOX = (0, 0, 160, 163)
FRAME_BOX = (162, 48, 640, 106)
INNER = (172, 60, 631, 95)  # left, top, right (exclusive), bottom (exclusive)


def core():
    src = Image.open(os.path.join(SRC, "CoreBar.png")).convert("RGBA")
    src.crop(TOOTH_BOX).save(os.path.join(OUT, "Hud_CoreTooth.png"))

    # gradient: the bar is a left-to-right gradient, so a clean column is one colour from top to bottom.
    # Columns the text (white letters + their darker edge) touches are not, and are interpolated from their clean neighbours.
    l, t, r, b = INNER
    text_cols = set()
    for x in range(l, r):
        column = [src.getpixel((x, y)) for y in range(t, b)]
        if max(abs(p[n] - column[len(column) // 2][n]) for p in column for n in range(3)) > 6:
            text_cols.update(range(x - 3, x + 4))
    cols = [None if x in text_cols else src.getpixel((x, (t + b) // 2)) for x in range(l, r)]
    filled = list(cols)
    i = 0
    while i < len(filled):
        if filled[i] is None:
            j = i
            while j < len(filled) and filled[j] is None:
                j += 1
            a = filled[i - 1] if i > 0 else filled[j]
            c = filled[j] if j < len(filled) else a
            for k in range(i, j):
                f = (k - i + 1) / (j - i + 1)
                filled[k] = tuple(int(round(a[n] + (c[n] - a[n]) * f)) for n in range(4))
            i = j
        i += 1
    fill = Image.new("RGBA", (r - l, b - t))
    for x, colour in enumerate(filled):
        for y in range(b - t):
            fill.putpixel((x, y), colour[:3] + (255,))
    fill.save(os.path.join(OUT, "Hud_CoreFill.png"))

    # frame: the hole is cut out; where the letters stick out over the straight top/bottom border, that column of the border is
    # copied from a clean column (the border is straight there).
    frame = src.crop(FRAME_BOX)
    fl, ft = FRAME_BOX[0], FRAME_BOX[1]
    clean_x = next(x for x in range(l + 20, r) if x not in text_cols)
    for y in range(frame.height):
        for x in range(frame.width):
            sx, sy = x + fl, y + ft
            if l <= sx < r and t <= sy < b:
                frame.putpixel((x, y), (0, 0, 0, 0))
            elif sx in text_cols and l <= sx < r:
                frame.putpixel((x, y), src.getpixel((clean_x, sy)))
    frame.save(os.path.join(OUT, "Hud_CoreFrame.png"))
    print("wrote Hud_CoreTooth / Hud_CoreFill", fill.size, "/ Hud_CoreFrame", frame.size)


def copies():
    # OtherRow (icon + bar) was replaced by OtherIcon (icon only) on 2026-10-17; its source stays in HudSource.
    for name in ("PlayerFrame", "PlayerGaugeBack", "PlayerGaugeFill", "OtherIcon"):
        shutil.copyfile(os.path.join(SRC, name + ".png"), os.path.join(OUT, "Hud_" + name + ".png"))
        print("copied Hud_" + name + ".png")


def gray():
    gray_src = os.path.join(SRC, "Gray")
    shutil.copyfile(os.path.join(gray_src, "HP_frame.png"), os.path.join(OUT, "Hud_PlayerFrameGray.png"))
    gauge = Image.open(os.path.join(gray_src, "skill_gage.png")).convert("RGBA")
    gauge = gauge.crop(gauge.getchannel("A").getbbox())
    gauge.save(os.path.join(OUT, "Hud_PlayerGaugeGray.png"))
    # the empty part of the gauge (2026-12-07, user: "the not-filled part should be one dark colour"): same shape, flat 50% grey
    # (50% grey = exactly the tint colour with the overlay shader; the HUD then darkens it with UIOverlayTint.brightness).
    solid = Image.new("RGBA", gauge.size, (128, 128, 128, 0))
    solid.putalpha(gauge.getchannel("A"))
    solid.save(os.path.join(OUT, "Hud_PlayerGaugeSolid.png"))
    print("wrote Hud_PlayerFrameGray.png / Hud_PlayerGaugeGray.png / Hud_PlayerGaugeSolid.png", gauge.size)
    portrait_mask()


# The player's standing art in the card of HP_frame (2026-12-08, user: "use the standing art for my own icon").
# Mask = the dark inside of the tilted card + everything above it in the same columns (so the head can pop out above the card,
# like the old pink panel). HudPanelsBuilder places it at px (0, -MASK_TOP) of the frame, size MASK_W x (MASK_TOP + MASK_BOTTOM).
CARD_BOX = (28, 38, 269, 284)  # x0, y0, x1, y1 of the dark card in HP_frame (1240x360)
MASK_TOP = 90                  # extra rows above the frame for the head
MASK_W = CARD_BOX[2]
MASK_BOTTOM = CARD_BOX[3]


def portrait_mask():
    frame = Image.open(os.path.join(OUT, "Hud_PlayerFrameGray.png")).convert("RGBA")
    px = frame.load()
    x0, y0, x1, y1 = CARD_BOX
    mask = Image.new("RGBA", (MASK_W, MASK_TOP + MASK_BOTTOM), (255, 255, 255, 0))
    out = mask.load()
    for x in range(x0, x1):
        top = None
        for y in range(y0, y1):
            r, g, b, a = px[x, y]
            if a > 230 and (0.299 * r + 0.587 * g + 0.114 * b) < 51:
                if top is None:
                    top = y
                out[x, MASK_TOP + y] = (255, 255, 255, 255)
        if top is not None:
            for y in range(0, MASK_TOP + top):
                out[x, y] = (255, 255, 255, 255)
    mask.save(os.path.join(OUT, "Hud_PlayerPortraitMask.png"))
    print("wrote Hud_PlayerPortraitMask.png", mask.size)
    flame_shape(mask)


# Shape for the rainbow flame when the skill is ready (2026-12-08, user: like the aura around a fighter whose final move is ready).
# Opaque RGB (no alpha, so the importer does not bleed colours): R = the tilted card with its frames (where the flame starts),
# G = where the standing art may show (= the portrait mask). The flame shader adds the standing art's own alpha inside G,
# so the flame hugs the card AND the head popping out. HudPanelsBuilder places it at px FLAME_BOX of the frame.
FLAME_BOX = (-80, -210, 380, 340)  # x0, y0, x1, y1 in HP_frame px (460 x 550)


def flame_shape(mask):
    frame = Image.open(os.path.join(OUT, "Hud_PlayerFrameGray.png")).convert("RGBA")
    fx0, fy0, fx1, fy1 = FLAME_BOX
    w, h = fx1 - fx0, fy1 - fy0
    # card = dark inside of the card grown a little, but only where the frame art is (borders + thin frames, not the empty air)
    card = Image.new("L", frame.size, 0)
    cpx, fpx = card.load(), frame.load()
    x0, y0, x1, y1 = CARD_BOX
    for y in range(y0, y1):
        for x in range(x0, x1):
            r, g, b, a = fpx[x, y]
            if a > 230 and (0.299 * r + 0.587 * g + 0.114 * b) < 51:
                cpx[x, y] = 255
    grown = card.filter(ImageFilter.MaxFilter(41))
    alpha = frame.getchannel("A").point(lambda v: 255 if v > 128 else 0)
    alpha = alpha.crop((0, 0, 300, frame.size[1]))
    alpha_full = Image.new("L", frame.size, 0)
    alpha_full.paste(alpha, (0, 0))
    card = ImageChops.lighter(card, ImageChops.multiply(grown, alpha_full))
    out = Image.new("RGB", (w, h), (0, 0, 0))
    red = Image.new("L", (w, h), 0)
    red.paste(card, (-fx0, -fy0))
    green = Image.new("L", (w, h), 0)
    green.paste(mask.getchannel("A"), (-fx0, -fy0 - MASK_TOP))
    out = Image.merge("RGB", (red, green, Image.new("L", (w, h), 0)))
    out.save(os.path.join(OUT, "Hud_PlayerFlameShape.png"))
    print("wrote Hud_PlayerFlameShape.png", out.size)
    other_flame_shape()


# Same rainbow flame for the 3 other players' round icons (2026-12-08). R = the round icon, G = everywhere
# (the face icon is not masked, so the shader adds the whole face's alpha). Placed at px OTHER_FLAME_BOX of the 89x81 row.
OTHER_FLAME_BOX = (-40, -90, 130, 110)  # x0, y0, x1, y1 (170 x 200)


def other_flame_shape():
    icon = Image.open(os.path.join(OUT, "Hud_OtherIcon.png")).convert("RGBA")
    x0, y0, x1, y1 = OTHER_FLAME_BOX
    w, h = x1 - x0, y1 - y0
    red = Image.new("L", (w, h), 0)
    red.paste(icon.getchannel("A").point(lambda v: 255 if v > 128 else 0), (-x0, -y0))
    out = Image.merge("RGB", (red, Image.new("L", (w, h), 255), Image.new("L", (w, h), 0)))
    out.save(os.path.join(OUT, "Hud_OtherFlameShape.png"))
    print("wrote Hud_OtherFlameShape.png", out.size)


if __name__ == "__main__":
    core()
    copies()
    gray()
