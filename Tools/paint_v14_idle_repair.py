"""Author the repaired V14 cels. The complete, registered images are played as sprites."""
import argparse
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

MASTER_ATLAS = "LightSpirit_Idle_6F_DrawnFlame.png"

# Midsection, curled tip, left drift, scarf fall, scarf drift, shoulder lift.
# Curl and scarf follow the middle of the flame on different beats.
POSES = [
    (0, 0, 0, 0, 0, 0, .17),
    (3, 0, -.4, 0, 0, .10, .107),
    (8, 1, -1, .7, -.4, .38, .106),
    (14, 5, -2, 3, -1, .63, .099),
    (19, 10, -3, 6, -2, .55, .097),
    (18, 13, -3.4, 8, -3, .30, .105),
    (13, 13, -2.8, 7, -3.2, .05, .115),
    (7, 10, -2, 3, -3, -.12, .115),
    (1, 5, -1, -3, -3, -.11, .108),
    (-3, 0, -.35, -8, -3.5, -.06, .104),
    (-1.5, -1, 0, -5, -2, -.03, .109),
    (0, 0, 0, -1.5, -.6, 0, .16),
]

# Ink curve of the short curl, traced from Idle_00. The bow's crest is outside
# this path. Each control point carries middle/tip weights; the root is locked.
CURL = [
    ((111.8,205,0,0),),
    ((116,180,.06,0),(132,170,.18,0),(148,158,.30,.05)),
    ((162,150,.42,.18),(166,141,.28,.55),(157,135,.10,.88)),
    ((148,128,.06,.95),(133,132,.03,.98),(126,135,0,1)),
    ((119,139,0,1),(121,131,0,1),(128,123,.10,.88)),
    ((143,108,.49,.34),(163,105,.86,.10),(180,109,1,0)),
    ((200,114,1,0),(213,131,.95,.03),(212,150,.74,.05)),
    ((211,163,.49,.03),(204,171,.31,0),(196,177,.16,0)),
    ((187,182,.07,0),(177,194,0,0),(197,195.5,0,0)),
    ((209,196.5,0,0),(217,199.5,0,0),(222,203,0,0)),
]


def ramp(lo, hi, value):
    value = np.clip((value - lo) / (hi - lo), 0, 1)
    return value * value * (3 - 2 * value)


def contour(middle, tip, drift):
    def point(value):
        x, y, a, b = value
        return np.array((x + drift * (.7*a+b), y + middle*a + tip*b))

    start = point(CURL[0][0])
    result = [tuple(start)]
    for handles in CURL[1:]:
        p1, p2, end = (point(handle) for handle in handles)
        for t in np.linspace(0, 1, 21)[1:]:
            q = 1 - t
            result.append(tuple(q**3*start + 3*q*q*t*p1 + 3*q*t*t*p2 + t**3*end))
        start = end
    return result


def draw_curl(base, x, y, mid, tip, drift):
    aa = 4
    size = tuple(n * aa for n in base.size)
    outline = contour(mid, tip, drift)
    scaled = [(round(s*aa), round(t*aa)) for s,t in outline]
    close = [(222*aa,223*aa),(105*aa,223*aa)]
    paper = Image.new("L",size)
    ink = Image.new("L",size)
    p = ImageDraw.Draw(paper)
    p.polygon(scaled + close,fill=255)
    p.line(scaled,fill=255,width=11*aa,joint="curve")
    ImageDraw.Draw(ink).line(scaled,fill=255,width=5*aa,joint="curve")

    # Soft blue-grey paper shading extends from the stem into the round lobe.
    # A trace of the master paper's tooth is retained in the new painted fill.
    shade = np.exp(-(((x-185-drift*.45)/23)**2+((y-169-mid*.42)/39)**2))
    wash = np.exp(-(((x-177-drift*.22)/30)**2+((y-141-mid*.63)/22)**2))*.34
    tooth = np.clip(np.asarray(base,dtype=np.float32)[:,:,0]-241,-9,7)*.16
    shade += wash
    fill = np.stack((249-39*shade+tooth,251-31*shade+tooth,253-24*shade+tooth),axis=-1)
    outer = np.array(paper.resize(base.size,Image.Resampling.LANCZOS),dtype=np.float32)/255
    stroke = np.array(ink.resize(base.size,Image.Resampling.LANCZOS),dtype=np.float32)/255
    # The paper edge is cool white. Dark ink and fill use separate masks.
    inner = Image.new("L",size)
    ImageDraw.Draw(inner).polygon(scaled+close,fill=255)
    coverage = np.array(inner.resize(base.size,Image.Resampling.LANCZOS),dtype=np.float32)/255
    rgb = np.array([249,249,247])*(1-coverage[...,None])+fill*coverage[...,None]
    rgb = rgb*(1-stroke[...,None])+np.array([63,42,24])*stroke[...,None]
    cel = Image.fromarray(np.dstack((rgb,outer*255)).clip(0,255).astype("uint8"),"RGBA")

    # Float only the new contour above the unchanged head. The two stems keep
    # their original local coordinates as they merge into the face.
    strand = 1 - ramp(179,194,y)*(1-ramp(105,108,x))
    replace = (1-ramp(193,207,y))*(1-ramp(216,221,x))*ramp(90,106,x)*strand
    return Image.composite(cel,base,Image.fromarray((replace*255).astype("uint8")))


def paint_cel(base, x, y, pose):
    mid, tip, shift, fall, travel, breath, _ = pose
    cel = draw_curl(base,x,y,mid,tip,shift)
    # Pull the existing scarf motif into each authored tail pose. The field
    # reaches zero at the clasp, face, waist and visible edge of the arm.
    tail = (1-ramp(174,197,x))*ramp(325,352,y)*(1-ramp(391,410,y))
    shoulder = ramp(211,239,x)*(1-ramp(287,323,x))*ramp(326,339,y)*(1-ramp(350,382,y))
    src_x = x-tail*travel
    src_y = y-tail*fall + shoulder*breath*2
    # Resample locally in premultiplied colour to preserve the white cut edge.
    src = np.asarray(cel,dtype=np.float32)/255
    src[:,:,:3] *= src[:,:,3:]
    sx = np.clip(src_x,0,511)
    sy = np.clip(src_y,0,511)
    ix,iy = np.floor(sx).astype(int),np.floor(sy).astype(int)
    nx,ny = np.minimum(ix+1,511),np.minimum(iy+1,511)
    dx,dy=(sx-ix)[...,None],(sy-iy)[...,None]
    pixels = (src[iy,ix]*(1-dx)+src[iy,nx]*dx)*(1-dy)+(src[ny,ix]*(1-dx)+src[ny,nx]*dx)*dy
    pixels[:,:,:3] /= np.maximum(pixels[:,:,3:],.00001)
    return Image.fromarray((np.clip(pixels,0,1)*255+.5).astype("uint8"),"RGBA")


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("asset_directory",type=Path)
    parser.add_argument("output",type=Path)
    args=parser.parse_args()
    args.output.mkdir(parents=True,exist_ok=True)
    data=json.loads((args.asset_directory/"Idle_Slices.json").read_text())
    atlas=Image.open(args.asset_directory/MASTER_ATLAS).convert("RGBA")
    w=h=512
    master=atlas.crop((0,0,w,h))
    xx,yy=np.meshgrid(np.arange(w),np.arange(h))
    grid=Image.new("RGBA",(w*4,h*3))
    loop=[]
    for i,pose in enumerate(POSES):
        left=i%4*w
        top=i//4*h
        grid.alpha_composite(paint_cel(master,xx,yy,pose),(left,top))
        loop.append({"name":f"Idle_{i:02}", "rect_xywh":[left,grid.height-top-h,w,h],
                     "pivot_pixels":[213,41], "pivot_normalized":[213/w,41/h],"seconds":pose[-1]})
    data["atlas"]="LightSpirit_Idle_12F_DrawnFlameAligned.png"
    data["atlas_size"]=list(grid.size)
    data["loop"]=loop
    grid.save(args.output/data["atlas"],optimize=True)
    (args.output/"Idle_Slices.json").write_text(json.dumps(data,indent=2),encoding="utf-8")


if __name__=="__main__":
    main()
