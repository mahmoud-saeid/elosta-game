cd /tmp/proj
for c in casual_2 suit swat worker punk casual_hoodie; do
 [ -f assets/c/$c.glb ] || cp /tmp/assets/cc0/packs/quaternius-ultimatemodularcharacters/models/$c/$c.glb assets/c/
done
timeout 60 /tmp/Godot_v4.4.1-stable_linux.x86_64 --headless --import --path . >/dev/null 2>&1
for c in casual_2 suit swat worker; do
 NOBEARD=1 CLOSE=0 CHAR=$c timeout 40 xvfb-run -a -s "-screen 0 700x900x24" /tmp/Godot_v4.4.1-stable_linux.x86_64 --path . --rendering-driver opengl3 --resolution 500x800 --scene res://hero.tscn >/tmp/c.log 2>&1
done
ls /tmp/hero_*_Idle_Neutral_0.png
