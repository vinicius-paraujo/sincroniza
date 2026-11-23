# Draws a skin's menu preview from its Knight sheet: the first frame of the Turn animation, enlarged so the menu
# does not have to stretch a small frame. The frame is only about 67 x 126 pixels, so a plain filter blurs it;
# Real-ESRGAN's anime model keeps the drawn outlines sharp.
# Usage: py -I preview.py <realesrgan-ncnn-vulkan.exe> Knight.png Preview.png
import os
import subprocess
import sys
import tempfile
from PIL import Image

# Where the frame sits in the game's 4096 atlas, read from the game's sprite definition (UVs of turn001).
# The fractions also hold for sheets scaled down in the same proportion.
LEFT, RIGHT = 0.9355471, 0.951904058
BOTTOM, TOP = 0.942871332, 0.9736326
# Twice the preview box at 1080p, so the portrait stays sharp on larger screens.
HEIGHT = 1092
# Transparent margin around the frame, so the model never sees the drawing touch the image border.
MARGIN = 4
SCALE = 4

upscaler, knight, output = sys.argv[1:4]
sheet = Image.open(knight).convert('RGBA')
width, height = sheet.size
# Unity's UVs grow upwards; image rows grow downwards.
box = (round(LEFT * width) - MARGIN, round((1 - TOP) * height) - MARGIN,
       round(RIGHT * width) + MARGIN, round((1 - BOTTOM) * height) + MARGIN)
frame = sheet.crop(box)


def enlarge(image, folder, name):
    source, target = os.path.join(folder, name + '.png'), os.path.join(folder, name + '-x.png')
    image.save(source)
    subprocess.run([upscaler, '-i', source, '-o', target, '-n', 'realesrgan-x4plus-anime', '-s', str(SCALE)],
                   check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    return Image.open(target)


with tempfile.TemporaryDirectory() as folder:
    # The model ignores transparency, so colour (over black, the outline colour) and alpha go through it apart.
    colour = Image.new('RGB', frame.size, (0, 0, 0))
    colour.paste(frame.convert('RGB'), mask=frame.split()[3])
    preview = enlarge(colour, folder, 'colour').convert('RGB')
    preview.putalpha(enlarge(frame.split()[3].convert('RGB'), folder, 'alpha').convert('L'))

margin = MARGIN * SCALE
preview = preview.crop((margin, margin, preview.width - margin, preview.height - margin))
preview = preview.resize((round(preview.width * HEIGHT / preview.height), HEIGHT), Image.Resampling.LANCZOS)
preview.save(output, optimize=False)
