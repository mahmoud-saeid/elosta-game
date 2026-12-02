run() { BS=$1 BY=$2 BZ=$3 CLOSE=1 CHAR=casual_2 timeout 40 xvfb-run -a -s "-screen 0 900x1100x24" /tmp/Godot_v4.4.1-stable_linux.x86_64 --path . --rendering-driver opengl3 --resolution 500x600 --scene res://hero.tscn >/tmp/h1.log 2>&1; cp /tmp/hero_casual_2_Idle_Neutral_1.png /tmp/bt_$4.png; }
run 1.0 0.06 0.10 a
run 1.05 0.05 0.115 b
python3 -c "
from PIL import Image
a=Image.open('/tmp/bt_a.png');b=Image.open('/tmp/bt_b.png');s=Image.new('RGB',(a.width*2,a.height));s.paste(a,(0,0));s.paste(b,(a.width,0));s.save('/downloads/bt.png')"
