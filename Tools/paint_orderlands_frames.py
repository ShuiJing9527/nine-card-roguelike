"""Paint the registered Orderlands cut-paper cels from the approved source artwork."""
import argparse
import json
import math
import re
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "nine-card-roguelike/Assets/Presentation/OrderlandsDaylight"
SUPERSAMPLE = 2
RESAMPLE = Image.Resampling.BICUBIC


def read(path):
    return Image.open(ART / path).convert("RGBA")


def rotate(point, angle):
    rad = math.radians(angle)
    x, y = point
    return np.array((x * math.cos(rad) - y * math.sin(rad), x * math.sin(rad) + y * math.cos(rad)))


class Cel:
    def __init__(self, size, pivot, ppu, aa=1):
        self.size, self.aa = size, aa
        self.pivot = np.array(pivot, dtype=float) * aa
        self.ppu = ppu * aa
        self.image = Image.new("RGBA", tuple(aa * n for n in size))

    def pixel(self, point):
        return tuple(self.pivot + np.asarray(point) * (self.ppu, -self.ppu))

    def paste(self, image, center, source_ppu, angle=0, scale=(1, 1), pivot=(.5, .5)):
        # Pillow's inverse mapping lets all pieces share one unsnapped registration.
        rad = math.radians(angle)
        c, s = math.cos(rad), math.sin(rad)
        x, y = self.pixel(center)
        kx, ky = source_ppu / (self.ppu * np.array(scale))
        px, py = np.asarray(image.size) * pivot
        coeff = (c*kx, -s*kx, px-c*kx*x+s*kx*y, s*ky, c*ky, py-s*ky*x-c*ky*y)
        self.image.alpha_composite(image.transform(self.image.size, Image.Transform.AFFINE, coeff, RESAMPLE))

    def ready(self):
        return self.image.resize(self.size, Image.Resampling.LANCZOS) if self.aa > 1 else self.image


def remap(img, u, v):
    # Bilinear sampling in premultiplied color keeps the thin cream rim clean.
    src = np.array(img, dtype=np.float32) / 255
    src[:, :, :3] *= src[:, :, 3:]
    height, width = src.shape[:2]
    x, y = u * (width - 1), v * (height - 1)
    x0, y0 = np.floor(x).astype(int), np.floor(y).astype(int)
    dx, dy = (x-x0)[..., None], (y-y0)[..., None]
    valid = ((x >= 0) & (x < width) & (y >= 0) & (y < height))[..., None]
    xa, xb = np.clip(x0, 0, width-1), np.clip(x0+1, 0, width-1)
    ya, yb = np.clip(y0, 0, height-1), np.clip(y0+1, 0, height-1)
    dst = ((src[ya, xa]*(1-dx)+src[ya, xb]*dx)*(1-dy)+(src[yb, xa]*(1-dx)+src[yb, xb]*dx)*dy)*valid
    dst[:, :, :3] /= np.maximum(.0001, dst[:, :, 3:])
    return Image.fromarray((np.clip(dst, 0, 1)*255+.5).astype("uint8"), "RGBA")


def grid(img):
    return np.meshgrid(np.linspace(0, 1, img.width), np.linspace(0, 1, img.height))


def ramp(lo, hi, value):
    t = np.clip((value-lo)/(hi-lo), 0, 1)
    return t*t*(3-2*t)


PARTS = {key: read(f"RigPolish/{key}.png") for key in (
    "ScarfTorso", "FlameHead", "FeatherBow", "GripArm", "StringHand", "Arrow"
)}
HUNTER_PIVOT = (182, 380)
HUNTER_SIZE = (624, 416)
HUNTER_PPU = 132


def shaft(hand, nocked, poison, pose):
    """Paint one cel. All hand notation is absolute in the original ink-art coordinates."""
    raise_by, pull, bow_angle, reach = pose[:4]
    lean, scarf, flame, down, alpha = (list(pose[4:])+[0, 0, 0, 0, 1][len(pose[4:]):])[:5]
    # Feet keep their original spacing and sole line. Only the failing pose lowers the torso.
    foot_y = 1.289
    cel = Cel(HUNTER_SIZE, HUNTER_PIVOT, HUNTER_PPU, SUPERSAMPLE)
    u, v = grid(PARTS["ScarfTorso"])
    tail = (1-ramp(.10, .49, u))*ramp(.16, .42, v)*(1-ramp(.57,.79,v))
    upper = (1-ramp(.08, .78, v))
    torso = remap(PARTS["ScarfTorso"], u-lean*.055*upper, v+tail*scarf*.065 - upper*down*.15)
    cel.paste(torso, (-.12, -.719+foot_y), 267)
    u, v = grid(PARTS["FlameHead"])
    head = remap(PARTS["FlameHead"], u-flame*.069*(1-ramp(.04,.34,v)), v)
    cel.paste(head, (-.35+lean*.24, .517+foot_y-down*.65), 267, -lean*15,
              (1-.12*down, 1-.25*down))

    center = np.array((1.17+.03*raise_by+lean*.10, foot_y-.11+.17*raise_by-down*.33))
    arrow_axis = np.array((math.cos(math.radians(bow_angle)), math.sin(math.radians(bow_angle))))
    tip_hi, tip_lo = (center+rotate(p, bow_angle) for p in ((-.106,.354),(-.169,-1.050)))
    midpoint = np.array((-.135,-.285))
    knot_local = midpoint*(1-pull) + np.array((-1.37,-.285))*pull
    knot = center + rotate(knot_local, bow_angle)
    arrow_tip = knot + arrow_axis*1.945
    grip = center + rotate((.241,-.35), bow_angle)
    shoulder = np.array((-.01+lean*.16, foot_y-.431-down*.20))

    # The back arm is painted under the grip and string. Its wrist is registered to the knot.
    wrist = np.array((-.22, foot_y-.82-down*.28)) if hand is None else np.array(hand) + (0,foot_y)
    wrist = wrist*(1-reach)+knot*reach
    wrist_angle = -52+56*reach + 7*lean
    forearm_origin = wrist - rotate((.255,.012), wrist_angle)
    elbow = forearm_origin + rotate((-.215,-.052), wrist_angle)
    shoulder_back = np.array((-.365+lean*.15, foot_y-.32-down*.21))
    arm_shape = Image.new("RGBA", cel.image.size)
    pen = ImageDraw.Draw(arm_shape)
    joint = [cel.pixel(shoulder_back), cel.pixel(elbow)]
    pen.line(joint, fill=(250,223,168,255), width=round(.166*cel.ppu))
    pen.line(joint, fill=(173,117,64,255), width=round(.133*cel.ppu))
    pen.line(joint, fill=(243,214,158,255), width=round(.106*cel.ppu))
    cel.image.alpha_composite(arm_shape)

    cel.paste(PARTS["FeatherBow"], center, 316, bow_angle)
    strings = Image.new("RGBA", cel.image.size)
    pen = ImageDraw.Draw(strings)
    dots = [cel.pixel(p) for p in (tip_hi, knot, tip_lo)]
    pen.line(dots, fill=(108,74,37,245), width=max(2,round(.023*cel.ppu)), joint="curve")
    pen.line(dots, fill=(251,218,152,250), width=max(1,round(.011*cel.ppu)), joint="curve")
    cel.image.alpha_composite(strings)
    if nocked:
        cel.paste(PARTS["Arrow"], arrow_tip, 245, bow_angle, pivot=(.974,.475))
        if poison:
            crystal = Image.new("RGBA",cel.image.size)
            pen = ImageDraw.Draw(crystal)
            x,y = cel.pixel(arrow_tip + np.array((-.13,0)))
            for dx,dy,s in ((0,0,7),(-9,-4,4),(-15,6,3)):
                dx,dy,s = (value * cel.aa for value in (dx,dy,s))
                pen.polygon([(x+dx-s,y+dy),(x+dx,y+dy-s),(x+dx+s,y+dy),(x+dx,y+dy+s)],
                            fill=(167,105,198,220))
            cel.image.alpha_composite(crystal)

    arm_vector = grip-shoulder
    arm_angle = math.degrees(math.atan2(arm_vector[1],arm_vector[0]))-2.5
    scale_x = np.linalg.norm(arm_vector) / 1.188
    scale_y = scale_x * (.71 + .08*raise_by)
    origin = shoulder - rotate((-.571*scale_x,-.011*scale_y),arm_angle)
    cel.paste(PARTS["GripArm"], origin, 242, arm_angle, (scale_x,scale_y))
    cel.paste(PARTS["StringHand"], forearm_origin, 330, wrist_angle)
    image = cel.ready()
    if alpha != 1:
        image.putalpha(image.getchannel("A").point(lambda a: int(a*alpha)))
    return image, tuple(round(value, 4) for value in arrow_tip)


def hero(pose, hand=None, arrow=False, poison=False):
    return shaft(hand, arrow, poison, pose)


REST = (0,0,-29,0)
FULL = (1,1,0,1)
START = (.2,0,-24,0)
LIFT = (.64,0,-13,.14)
PARALLEL = (1,0,0,1)
DRAW = (.99,.61,1,1,0,.1,.1)
FAN = (1,1,-4,1,.14,.32,.15)
FAN_LIFT = (.82,0,-9,.19,.16,.33,.1)


def paint_hunter(write):
    idle = [hero(REST),hero((*REST,0,-.25,.32)),hero((*REST,0,.25,.67)),
            hero((*REST,0,.52,.29)),hero((*REST,0,-.17,-.15))]
    write("Hunter","idle",idle,[2.53,.14,.15,.14,.18],HUNTER_PPU,HUNTER_PIVOT)
    for key,poses,durations in (
        ("draw", [hero(START),hero(LIFT),hero(PARALLEL,arrow=True),hero(DRAW,arrow=True),hero(FULL,arrow=True)],
         [.06,.10,.06,.09,.18]),
        ("heavy", [hero(START),hero(LIFT),hero(PARALLEL,arrow=True),hero(DRAW,arrow=True),hero(FULL,arrow=True),
                    hero((1,1,-1,1,-.10,-.13,.14),arrow=True)], [.07,.10,.08,.11,.14,.26]),
        ("fan", [hero(START),hero(FAN_LIFT),hero((1,.16,-4,1,.14,.34,.13),arrow=True),
                 hero((1,.66,-4,1,.14,.34,.13),arrow=True),hero(FAN,arrow=True)], [.06,.09,.09,.09,.17]),
        ("poison",[hero(START),hero(LIFT),hero(PARALLEL,arrow=True),hero(DRAW,arrow=True,poison=True),
                   hero(FULL,arrow=True,poison=True)], [.05,.09,.07,.09,.18]),
        ("snap",[hero((.49,0,-15,.05)),hero((1,.17,0,1),arrow=True),hero(FULL,arrow=True)], [.085,.06,.09]),
    ):
        write("Hunter",key,poses,durations,HUNTER_PPU,HUNTER_PIVOT,poses[-1][1])

    loose=(-.35,-.42)
    for key,poses,times in (
        ("loose", [hero((1,-.14,3,0,.10,-.09,.12),(-.54,-.37)),
                   hero((1,.10,-2,0,.04,.24,-.12),(-.44,-.39)),
                   hero((1,0,0,0),loose)], [.037,.035,.048]),
        ("loose-heavy", [hero((1,-.20,6,0,-.25,-.52,.39),(-.72,-.31)),
                         hero((1,.08,-2,0,-.15,-.19,.2),(-.55,-.40)),hero((1,0,0,0),loose)], [.06,.06,.10]),
        ("loose-fan", [hero((1,-.10,-7,0,.27,.51,.25),(-.63,-.48)),
                       hero((1,.08,-3,0,.14,.62,.35),(-.50,-.44)),hero((1,0,-3,0),loose)], [.055,.065,.083]),
        ("loose-snap", [hero((1,-.13,2,0,.10,.26,.13),(-.54,-.44)),hero((.96,0,0,0),loose)], [.042,.09]),
        ("lower", [hero((.92,0,-3,0),loose),hero((.66,0,-11,0,.06,.28,.05),(-.30,-.53)),
                   hero((.32,0,-21,0,0,.24,.1),(-.26,-.70)),hero(REST)], [.055,.073,.08,.13]),
        ("ward",[hero(REST),hero((0,0,-31,0,-.13,.32,.09),(-.10,-.6)),
                 hero((0,0,-28,0,-.15,.3,.11),(.18,-.45))], [.07,.10,.19]),
        ("dodge-ready",[hero(REST),hero((0,0,-33,0,-.12,-.35,-.05,.17),(-.44,-.59)),
                        hero((0,0,-35,0,-.08,-.49,-.11,.24),(-.37,-.64))], [.07,.07,.13]),
        ("dodge",[hero((0,0,-35,0,-.48,.50,.16,.23),(-.48,-.77)),
                  hero((0,0,-40,0,-.71,.37,.07,.24),(-.62,-.84)),
                  hero((0,0,-32,0,-.36,-.27,-.15,.10)),hero(REST)], [.065,.075,.065,.07]),
        ("block",[hero((.24,0,-18,0,-.16,-.26,.07),(.04,-.51)),hero((.37,0,-13,0,-.26,.31,.06),(.12,-.43)),
                  hero((.13,0,-24,0,-.08,.21,0)),hero(REST)], [.055,.06,.06,.058]),
        ("dispel",[hero(REST),hero((0,0,-31,0,-.02,-.32,.12),(.15,-.43)),
                   hero((0,0,-28,0,.24,.61,.24),(.72,-.48)),hero((0,0,-26,0,.12,.38,.15),(.84,-.57))], [.065,.075,.07,.135]),
        ("focus",[hero(START),hero(LIFT,(-.19,-.58)),hero((.84,0,-8,0,.13,.25,.12),(-.06,-.52)),
                  hero((.91,0,-6,0,.15,.11,.17),(-.12,-.54))], [.11,.10,.12,.19]),
        ("support-return",[hero((.07,0,-26,0,.03,.16,.07),(-.22,-.68)),hero(REST)], [.11,.12]),
        ("focus-return",[hero((.66,0,-12,0,.09,.18,.07),(-.15,-.6)),hero((.24,0,-23,0,.02,.12,0)),hero(REST)], [.08,.09,.15]),
        ("death",[hero((0,0,-37,0,-.22,.13,-.15,.13)),hero((0,0,-48,0,-.33,.11,-.28,.35)),
                  hero((0,0,-63,0,-.42,-.32,-.35,.57)),hero((0,0,-68,0,-.51,-.33,-.41,.75,.72)),
                  hero((0,0,-71,0,-.53,-.10,-.45,.85,.37)),hero((0,0,-72,0,-.53,0,-.48,.88,.0))],
         [.12,.12,.13,.12,.13,.09]),
    ):
        write("Hunter",key,poses,times,HUNTER_PPU,HUNTER_PIVOT)

    for key, direction in (("hit-right",-1),("hit-left",1)):
        poses = [hero((*REST,direction*.40,.06,.11)),hero((0,0,-30,0,direction*.9,-.25,.20,.035)),
                 hero((0,0,-37,0,direction*.64,-.60,-.29,.08)),hero((0,0,-32,0,direction*.25,.26,-.19)),
                 hero((*REST,direction*-.09,.17,.11)),hero(REST)]
        write("Hunter",key,poses,[.046,.061,.069,.062,.058,.080],HUNTER_PPU,HUNTER_PIVOT)


def jelly(img, ppu, pivot, size, pose, boss=False, palette=0, charge=0, alpha=1):
    height, width, skew, wave, side = pose
    u, v = grid(img)
    y = (1-v)
    shoulder = np.sin(np.pi * np.clip(v,0,1))**1.7
    indent = np.exp(-((v-.45)/.19)**2) * wave
    side_mask = ramp(.5,.90,u) if side > 0 else (1-ramp(.10,.5,u))
    sample = remap(img, u + (.02*skew + indent*side_mask*side) * shoulder, v + wave*.15*shoulder*(u-.5)*side)
    if boss and (palette or charge):
        pixels = np.array(sample).astype(np.float32)
        rgb = pixels[:,:,:3] / 255
        chroma = np.max(rgb,axis=-1)-np.min(rgb,axis=-1)
        cream = ramp(.48,.80,rgb[:,:,2])*ramp(.79,.98,rgb[:,:,0])*ramp(.76,.93,rgb[:,:,1])
        mask = ramp(.10,.29,chroma)*(1-cream) * (pixels[:,:,3]/255)
        if palette < 1:
            flat = np.array((.985,.38,.28))
            tint = max(0,palette)*.72
        elif palette < 2:
            blend = palette-1
            flat = np.array((.985,.38,.28))*(1-blend)+np.array((.33,.53,.94))*blend
            tint = .72+.06*blend
        else:
            flat = np.array((.33,.53,.94))
            tint = max(0,3-palette)*.78
        light = .65+np.max(rgb,axis=-1)*.37
        mix = mask * tint
        rgb = rgb*(1-mix[:,:,None])+flat*light[:,:,None]*mix[:,:,None]
        focus = np.exp(-((u-(.26 if palette>1.5 else .48))/.28)**2-((v-.54)/.29)**2)
        accent = np.array((.46,.86,1)) if palette > 1.5 else np.array((1,.69,.23))
        level = np.clip(focus*charge*mask,0,.77)
        rgb = rgb*(1-level[:,:,None])+accent*level[:,:,None]
        pixels[:,:,:3] = np.clip(rgb*255,0,255)
        sample = Image.fromarray(pixels.astype("uint8"),"RGBA")
    # Shear comes from a second painted deformation around the sole; no runtime scale.
    u,v = grid(sample)
    sample = remap(sample,u-skew*(1-v)*.13,v)
    if alpha < 1:
        sample.putalpha(sample.getchannel("A").point(lambda a: round(a*alpha)))
    cel = Cel(size,pivot,132,1)
    # Anchor the image's painted underside separately from its padded edge.
    foot = 1.145 if boss else .686
    cel.paste(sample,(0,foot*height),ppu, scale=(width,height))
    return cel.ready()


def paint_slime(write, boss):
    skin = "Prism" if boss else "Common"
    src = read(("Prism" if boss else "Common")+"Slime.png")
    ppu = 164 if boss else 171
    size = (588,416) if boss else (408,278)
    pivot = (size[0]//2,size[1]-45)
    steady = (1,1,0,0,-1)
    if boss:
        poses = {
            "idle": ([steady,(1.012,1,0,0,-1),(1.027,1,0,0,-1),(1.014,1,0,0,-1),steady],
                     [2.99,.19,.24,.22,.35]),
            "crouch": ([steady,(.91,1.055,.10,0,-1),(.73,1.14,.33,0,-1),(.61,1.22,.32,0,-1)],[.12,.13,.12,.15]),
            "hop": ([(.66,1.19,.34,0,-1),(1.19,.98,-.65,0,-1),(1.25,.94,-.75,0,-1),
                     (1.04,1.12,-.85,.06,-1),(.91,1.17,-.73,.11,-1)],[.06,.09,.10,.08,.07]),
            "settle": ([(.91,1.17,-.73,.11,-1),(.68,1.25,-.34,.16,-1),(1.045,.985,-.12,0,-1),steady],
                       [.095,.102,.10,.06]),
            "return": ([(1.09,.98,.39,0,-1),(1.07,1,.59,0,-1),(1.03,1.03,.30,0,-1),(.91,1.10,0,0,-1)],
                       [.095,.095,.11,.15]),
            "home": ([(.91,1.10,0,0,-1),(.87,1.12,0,0,-1),(1.045,1,0,0,-1),steady],[.04,.07,.07,.07]),
            "gather": ([steady,(1.05,.98,0,0,-1),(1.1,.94,0,0,-1),(1.085,.93,0,0,-1)],[.10,.16,.18,.16]),
            "gather-return": ([(1.13,.94,0,0,-1),(1.02,1.06,0,0,-1),(.97,1.05,0,0,-1),steady],[.08,.1,.08,.08]),
            "blue": ([steady,(.96,1.01,-.10,0,-1),(.89,1.05,-.18,0,-1),(.81,1.10,-.31,0,-1),
                      (.81,1.10,-.35,0,-1)],[.12,.11,.12,.17,.13]),
            "push": ([(.82,1.12,-.34,0,-1),(.89,1.12,-.65,.11,-1),(.94,1.19,-.86,.19,-1),
                      (1.04,1.19,-.72,.14,-1)],[.039,.04,.04,.05]),
            "blue-return": ([(1.04,1.19,-.72,.14,-1),(.93,1.14,-.34,.10,-1),
                             (1.06,.99,.10,.03,1),(1.025,1,0,0,-1),steady],[.052,.056,.061,.058,.085]),
            "death": ([steady,(.94,.97,-.07,.04,-1),(.83,.86,-.11,.1,-1),(.62,.79,-.17,.13,-1),
                       (.38,.65,-.13,0,-1),(.23,.46,0,0,-1),(.12,.24,0,0,-1)],[.1,.11,.11,.11,.12,.11,.095]),
        }
    else:
        poses = {
            "idle": ([steady,(1.027,1,0,0,-1),(1.054,1,0,0,-1),(1.022,1,0,0,-1),steady],
                     [1.44,.085,.11,.12,.30]),
            "crouch": ([steady,(.90,1.034,.06,0,-1),(.74,1.17,.18,0,-1)],[.075,.075,.12]),
            "hop": ([(.77,1.15,.13,0,-1),(1.14,.94,-.49,0,-1),(1.21,.91,-.57,0,-1),
                     (1.01,1.05,-.58,.04,-1),(.89,1.12,-.52,.08,-1)],[.046,.054,.075,.058,.067]),
            "settle": ([(.89,1.12,-.52,.08,-1),(.74,1.19,-.29,.13,-1),
                        (1.07,.97,-.1,.01,-1),steady],[.059,.067,.058,.052]),
            "return": ([(1.08,.97,.19,0,-1),(1.06,.99,.27,0,-1),(1.01,1.02,.12,0,-1),(.94,1.08,0,0,-1)],
                       [.075,.075,.077,.066]),
            "home": ([(.94,1.08,0,0,-1),(.88,1.12,0,0,-1),(1.036,1,0,0,-1),steady],[.038,.045,.059,.059]),
            "death": ([steady,(.85,1.04,-.09,.12,-1),(.65,.92,-.1,.12,-1),(.34,.73,-.07,0,-1),
                       (.17,.49,0,0,-1),(.08,.21,0,0,-1)],[.065,.08,.10,.095,.11,.068]),
        }
    for direction,side in (("hit-left",-1),("hit-right",1)):
        magnitude = .31 if boss else .23
        poses[direction] = ([steady,(.95,1.025,-.18*side,magnitude,side),
                             (.93,1.045,-.29*side,magnitude*.72,side),
                             (1.01,1.01,.12*side,magnitude*.46,-side),
                             (1.032,.99,.07*side,magnitude*.13,-side),steady],
                            [.031,.055,.081,.052,.06,.066])
    for phase in (range(3) if boss else range(1)):
        for label,(samples,seconds) in poses.items():
            if boss and ((label.startswith("blue") or label == "push") and phase != 2
                         or label.startswith("gather") and phase != 1):
                continue
            glow = {
                "idle": [0,.04,.10,.035,0],
                "gather": [0,.25,.58,.82], "gather-return":[.65,.37,.11,0],
                "blue": [0,.07,.24,.57,.76], "push":[.76,.84,.89,.63],
                "blue-return":[.56,.34,.19,.04,0],
                "death": ([.04,.21,.47,.65,.51,.24,0] if boss else [0]*6)
            }.get(label,[0]*len(samples))
            alpha = ([1,1,1,.91,.60,.31,0] if boss else [1,1,.97,.69,.40,0]) if label=="death" else [1]*len(samples)
            frames = [jelly(src,ppu,pivot,size,pose,boss,phase,g,a) for pose,g,a in zip(samples,glow,alpha)]
            write(skin,f"{phase}-{label}" if boss else label,frames,seconds,132,pivot)
    if boss:
        for before,after in ((0,1),(1,2),(2,0)):
            start, end = (2,3) if before==2 else (before,after)
            frames = [jelly(src,ppu,pivot,size,steady,True,start+(end-start)*f,.30*math.sin(f*math.pi))
                      for f in (0,.19,.43,.68,.86,1)]
            write(skin,f"phase-{before}-{after}",frames,[.06,.074,.09,.084,.084,.11],132,pivot)


def paint_scenery(write):
    settings = {
        "SacredFire": ("SacredFire.png",.023,.055),
        "GrassClump": ("GrassClump.png",.034,0),
        "Bellflower": ("Bellflower.png",.048,0),
        "Foreground_Bellflower": ("RigPolish/Foreground_Bellflower.png",.038,0),
        "Vine": ("Vine.png",.027,0),
        "OakCanopy": ("OakCanopy.png",.018,0),
        "WideLeaves": ("WideLeaves.png",.024,0),
        "FlowerBush": ("FlowerBush.png",.018,0),
        "Daisy": ("Daisy.png",.034,0),
    }
    for key,(file,bend,stretch) in settings.items():
        src = read(file)
        width,height = src.size
        meta = (ART/file).with_suffix(".png.meta").read_text()
        ppu = float(re.search(r"spritePixelsToUnits: ([\d.]+)",meta)[1])
        match = re.search(r"spritePivot: \{x: ([\d.]+), y: ([\d.]+)",meta)
        pivot = (width*float(match[1]),height*(1-float(match[2])))
        u,v = grid(src)
        weight = (v if key=="Vine" else 1-v)**1.9
        amplitudes = (0,.55,1,.66,.08,-.45,-.18) if key!="SacredFire" else (0,.66,-.28,1,.36,-.54)
        frames = [remap(src,u-f*bend*weight,v-stretch*f*weight) for f in amplitudes]
        times = [.65,.48,.55,.62,.48,.47,.56] if key!="SacredFire" else [.10,.115,.083,.078,.10,.092]
        write("Stage",key,frames,times,ppu,pivot)


def paint_effects(write):
    keys = ("AirGather","WardSeal","ShieldChip","PoisonMist","PoisonTick","JellyDust","PrismThump",
            "BlueShot","BlueTail","BlueCrash","RedGather","EyePin","FocusReticle","BrokenAim",
            "DispelWave","QuickHit","HeavyHit","FanHit","WindPass","WindSlip")
    for key in keys:
        src = read(f"SkillCues/{key}.png")
        width,height = src.size
        frames = []
        for index,(scale,opacity) in enumerate(((.39,.56),(.61,.91),(.84,1),(.96,.79),(1,.48),(.99,.12))):
            if key in ("BlueShot","BlueTail"):
                scale,opacity = (.92+.08*math.sin(index*math.pi/5), .80+.18*math.sin(index*math.pi/5))
            elif key in ("EyePin","FocusReticle"):
                scale,opacity = (1-.10*index, .95 if index<4 else .38)
            cel = Image.new("RGBA",src.size)
            patch = src.resize((max(1,round(width*scale)),max(1,round(height*scale))),RESAMPLE)
            patch.putalpha(patch.getchannel("A").point(lambda a: round(a*opacity)))
            cel.alpha_composite(patch,((width-patch.width)//2,(height-patch.height)//2))
            frames.append(cel)
        write("Effects",key,frames,[.06]*len(frames),240,(width/2,height/2))


def comparison(output):
    tiles = (
        ("Hunter","idle",0,"猎弓 · 待机"),("Hunter","draw",1,"猎弓 · 举弓"),("Hunter","draw",3,"猎弓 · 搭箭拉弦"),
        ("Hunter","heavy",5,"破风箭 · 拉满"),("Hunter","loose-fan",0,"多重扫射 · 松弦"),("Hunter","hit-right",2,"猎弓 · 受击后仰"),
        ("Common","crouch",2,"普通 · 压低蓄力"),("Common","hop",2,"普通 · 起跳"),
        ("Common","settle",1,"普通 · 触地压缩"),("Prism","0-hop",3,"彩虹 · 跳撞接触"),
        ("Prism","1-gather",3,"赤相 · 虹光凝聚"),("Prism","2-push",2,"蓝相 · 虹光喷射"),
    )
    sheet = Image.new("RGB",(1260,728),"#f0e5cd")
    pen = ImageDraw.Draw(sheet)
    try:
        heading = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc",28)
        caption = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc",19)
    except OSError:
        heading = caption = ImageFont.load_default()
    pen.text((24,10),"秩序之地 · 首次遭遇  /  关键姿势",fill="#453927",font=heading)
    for i,(group,key,index,label) in enumerate(tiles):
        x = 20+(i%4)*310
        y = 58+(i//4)*222
        pen.rounded_rectangle((x,y,x+290,y+206),9,fill="#dad6ad",outline="#a8986e",width=2)
        pen.line((x+15,y+171,x+275,y+171),fill="#b7ac81",width=1)
        path = output / group / key / f"{index+1:02}.png"
        image = Image.open(path).convert("RGBA")
        pivot = HUNTER_PIVOT if group == "Hunter" else (image.width/2,image.height-45)
        scale = min(268/image.width,162/image.height)
        image = image.resize((round(image.width*scale),round(image.height*scale)),Image.Resampling.LANCZOS)
        sheet.paste(image,(x+(94 if group=="Hunter" else 145)-round(pivot[0]*scale),
                           y+171-round(pivot[1]*scale)),image)
        pen.text((x+12,y+180),label,fill="#423821",font=caption)
    return sheet


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("output",type=Path)
    parser.add_argument("--sheet-only",action="store_true")
    args = parser.parse_args()
    output = args.output.resolve()
    output.mkdir(parents=True,exist_ok=True)
    if args.sheet_only:
        comparison(output).save(output.parent/"Key-Cels.png")
        return
    manifest = []

    def write(group,key,images,seconds,ppu,pivot,launch=(0,0)):
        entries = []
        folder = output/group/key
        folder.mkdir(parents=True,exist_ok=True)
        for idx,(value,time) in enumerate(zip(images,seconds)):
            image = value[0] if isinstance(value,tuple) else value
            stem = f"{idx+1:02}.png"
            image.save(folder/stem,optimize=True)
            entries.append({"file": f"{group}/{key}/{stem}", "seconds": time,
                            "pivotX": pivot[0]/image.width, "pivotY": 1-pivot[1]/image.height, "ppu": ppu})
        manifest.append({"group":group,"key":key,"frames":entries,"launchX":launch[0],"launchY":launch[1]})

    paint_hunter(write)
    paint_slime(write,False)
    paint_slime(write,True)
    paint_scenery(write)
    paint_effects(write)
    (output/"manifest.json").write_text(json.dumps({"strips":manifest},ensure_ascii=False,indent=2),encoding="utf-8")
    comparison(output).save(output.parent/"Key-Cels.png")


if __name__ == "__main__":
    main()
