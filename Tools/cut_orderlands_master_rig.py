"""Extract the Orderlands archer rig from one complete painted master."""
import argparse
import json
import math
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw


PPU = 350
PATCH = (239, 209, 154, 255)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("master", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    source = Image.open(args.master).convert("RGBA")
    output = args.output
    output.mkdir(parents=True, exist_ok=True)
    declarations = []

    def layer():
        return Image.new("RGBA", source.size)

    def segment(points, texture=None):
        factor = 2
        mask = Image.new("L", (source.width*factor, source.height*factor))
        ImageDraw.Draw(mask).polygon([(x*factor,y*factor) for x,y in points],fill=255)
        mask = mask.resize(source.size,Image.Resampling.LANCZOS)
        texture = source if texture is None else texture
        cut = texture.copy()
        cut.putalpha(ImageChops.multiply(mask,texture.getchannel("A")))
        return cut

    def emit(name, art, pivot, ppu=PPU):
        box = art.getchannel("A").getbbox()
        if box is None:
            raise ValueError(name)
        x0,y0,x1,y1 = box
        x0,y0 = max(0,min(x0,pivot[0])-3),max(0,min(y0,pivot[1])-3)
        x1,y1 = min(art.width,max(x1,pivot[0])+3),min(art.height,max(y1,pivot[1])+3)
        art = art.crop((x0,y0,x1,y1))
        art.save(output/f"{name}.png",optimize=True)
        declarations.append(dict(name=name,x=pivot[0],y=pivot[1],ppu=ppu,
                                 pivotX=(pivot[0]-x0)/art.width,pivotY=1-(pivot[1]-y0)/art.height))

    head = segment([(210,223),(597,230),(606,355),(602,448),(638,488),(681,542),(686,624),
                    (685,656),(677,683),(661,701),(631,721),(570,733),(523,728),(487,723),(430,728),(364,712),
                    (333,675),(215,644)])
    emit("Head",head,(545,721))
    cloth = segment([(272,820),(358,790),(428,743),(469,715),(510,716),(529,701),(557,706),
                     (580,720),(615,715),(648,732),(638,753),(604,761),(569,809),(521,816),
                     (475,826),(435,878),(391,903),(361,921),(344,944),(336,972),(245,972),(247,891)])
    emit("Scarf",cloth,(552,755))

    torso = layer()
    d = ImageDraw.Draw(torso)
    d.polygon([(451,747),(582,737),(623,760),(610,811),(606,846),(649,916),(604,974),
               (515,970),(431,974),(395,931),(427,865),(441,817)],fill=PATCH)
    torso.alpha_composite(segment([(446,772),(469,754),(549,744),(616,755),(625,802),
        (615,817),(603,852),(614,881),(644,909),(654,939),(617,971),(583,960),
        (547,951),(508,977),(457,985),(401,981),(406,934),(422,899),(446,840)]))
    emit("Torso",torso,(526,928))

    emit("NearLeg",segment([(391,919),(433,911),(516,920),(557,950),(527,980),(485,1002),
         (472,1031),(492,1091),(420,1110),(320,1090),(321,1021),(374,969)]),(466,928))
    emit("FarLeg",segment([(538,928),(594,901),(626,906),(655,933),(684,986),(698,1013),
         (725,1052),(732,1089),(559,1110),(531,1063),(568,1007),(539,979),(515,955)]),(582,935))

    cleaned_arm = source.copy()
    pixels = cleaned_arm.load()
    for y in range(711,818):
        center = round(663+(.31*(770-y) if y < 770 else .35*(y-770)))
        # Shift sample rows to follow the foreshortened arm's taper when erasing
        # the old painted string. The new string lives on separate attachment points.
        for x in range(center-9,center+10):
            pixels[x,y] = source.getpixel((x+28,y-4))
    upper = segment([(569,738),(612,729),(674,722),(699,727),(722,740),(722,785),(705,804),
                     (631,820),(597,818),(569,798)],cleaned_arm)
    emit("GripUpper",upper,(589,769))
    lower = segment([(667,730),(700,727),(766,716),(808,706),(840,707),(852,738),
                     (842,772),(816,786),(752,803),(698,802),(667,794)],cleaned_arm)
    emit("GripForearm",lower,(698,761))

    def skinned_bone(origin, endpoint, width):
        art = layer()
        d = ImageDraw.Draw(art)
        theta = math.atan2(endpoint[1]-origin[1],endpoint[0]-origin[0])
        delta = (-math.sin(theta),math.cos(theta))
        pts = [(x+delta[0]*width*i,y+delta[1]*width*i) for (x,y),i in
               ((origin,1),(endpoint,.88),(endpoint,-.88),(origin,-1))]
        d.polygon(pts,fill=PATCH)
        d.line([pts[0],pts[1]],fill=(165,112,58,255),width=6)
        d.line([pts[3],pts[2]],fill=(161,108,56,255),width=6)
        d.line([(origin[0]+delta[0]*width*.47,origin[1]+delta[1]*width*.47),
                (endpoint[0]+delta[0]*width*.35,endpoint[1]+delta[1]*width*.35)],fill=(250,225,177,255),width=9)
        return art

    emit("StringUpper",skinned_bone((426,752),(382,774),25),(426,752))
    fore = skinned_bone((382,774),(475,768),27)
    fore.alpha_composite(segment([(362,741),(400,728),(452,731),(498,740),(504,786),
                                   (483,806),(431,813),(376,815),(355,799),(350,770)]))
    emit("StringForearm",fore,(382,774))
    emit("StringHand",segment([(474,739),(503,750),(518,760),(526,780),(519,799),(503,814),
                               (480,811),(460,799),(454,781),(465,760)]),(480,775))

    # Master feather artwork. The grip under the fingers is recovered locally from
    # the nearest gold stock. The grip wrist and finger paint are separate cels.
    bow = segment([(591,12),(1020,12),(1020,1146),(697,1146),(703,1080),(711,1030),
                   (719,1010),(728,997),(740,975),(753,961),(750,945),(761,927),(751,912),
                   (755,893),(771,883),(785,874),(788,853),(792,830),(806,816),(809,796),
                   (834,784),(836,715),(806,705),(801,685),(786,669),(794,645),(776,630),
                   (789,595),(814,574),(817,548),(804,519),(779,499),(750,488),(730,470),
                   (706,459),(675,450),(648,438),(630,418),(609,403),(600,379),(585,360),
                   (582,317),(593,283)])
    d = ImageDraw.Draw(bow)
    d.polygon([(852,707),(898,706),(912,724),(903,766),(891,781),(856,780)],fill=(171,111,45,255))
    d.line([(873,709),(880,739),(873,778)],fill=(236,175,77,255),width=25)
    d.line([(870,711),(874,739),(869,778)],fill=(255,205,111,255),width=8)
    emit("WingBow",bow,(873,745))
    palm = layer()
    p = ImageDraw.Draw(palm)
    p.ellipse((807,702,885,784),fill=PATCH,outline=(170,113,63,255),width=5)
    palm.alpha_composite(segment([(813,710),(833,696),(858,697),(883,713),(884,759),
         (860,782),(823,792),(811,775),(801,748)]))
    emit("PalmBehind",palm,(873,745))
    emit("FingersFront",segment([(857,706),(891,698),(915,704),(920,747),(916,786),
         (895,794),(868,786),(851,773),(854,747)]),(873,745))

    string = Image.new("RGBA",(192,16))
    pen = ImageDraw.Draw(string)
    pen.rectangle((0,2,191,13),fill=(127,81,35,255))
    pen.rectangle((0,5,191,9),fill=(254,226,157,255))
    emit("String",string,(96,8),192)
    (output/"rig.json").write_text(json.dumps(dict(parts=declarations),indent=2),encoding="utf-8")


if __name__ == "__main__":
    main()
