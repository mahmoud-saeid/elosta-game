# ASSET-SPEC

**مواصفات موديلات العربيات والشخصيات / Car and character model specification**

**Version 1.0, 5 December 2026**
**Project: Elosta (Unity 6 port of the Godot game)**

كل الأرقام بالمتر ومقيسة من الملفات اللي اللعبة بتحمّلها فعلاً، مش تقديرات.
All numbers are in metres and measured from the files the game actually loads, not estimated.

**قاعدة واحدة قبل أي حاجة:** أي حاجة مكتوبة هنا بحروف لاتيني (أسماء العظام، أسماء المواد، أسماء الملفات، الأرقام) لازم تفضل زي ما هي بالحرف. ممنوع تتحول لعربي أو تتغير.
**One rule before anything else:** everything written here in Latin characters (bone names, material names, file names, numbers) must stay exactly as written. Do not translate or rename any of it.

---

## 1. العربيات / Cars

### 1.1 الأنواع وعدد كل نوع / Types and how many

الكود بيستخدم سبع موديلات. الجدول ده بيقول كل نوع دوره وفين بيظهر.
The game uses seven models. This table gives each one's role and where it appears.

| kind | الدور / role | العدد / how many | ملف / file | مثلثات / tris |
| --- | --- | --- | --- | --- |
| `taxi` | عربيات في الشارع + تاكسي بيتطلب من التليفون / street traffic + the taxi the player calls | 2 في الشارع + 1 لما تتصل / 2 in traffic + 1 on call | `Assets/Game/v2/taxi.gltf` | 19,010 |
| `sedan` | شارع + عربية المهمة التانية + مطاردة المهمة الخامسة / traffic + mission two car + mission five chase | 1 + 1 + 1 | `Assets/Game/v2/sedan.gltf` | 19,368 |
| `hatch` | شارع + عربية الحرامي في المهمة التالتة / traffic + the thief car in mission three | 1 + 1 | `Assets/Game/v2/hatch.gltf` | 18,484 |
| `microbus` | شارع + الميكروباص بتاع اللاعب في المهمة الأولى / traffic + the player's bus in mission one | 1 + 1 | `Assets/Game/v2/microbus.gltf` | 17,494 |
| `compact` | شارع / traffic only | 1 | `Assets/Game/v2/compact.gltf` | 15,217 |
| `police` | عربيات المطاردة، بتظهر مع النجوم / pursuit cars, spawned by heat | من 1 لـ 3 في المرة + زيادة / 1 to 3 at a time, plus extras | `Assets/Game/v2/police.gltf` | 19,930 |
| `tuktuk` | موجود في الطقم وليه لون، بس الكود الحالي مش بينزّله / in the asset set with its own paint rule, but the current build never spawns it | 0 | `Assets/Game/v2/tuktuk.gltf` | 11,899 |

الستة اللي بيظهروا في الشارع: `taxi, sedan, hatch, microbus, compact, taxi`.
The six that appear in the street are `taxi, sedan, hatch, microbus, compact, taxi`.

### 1.2 المقاسات / Dimensions

مقيسة من حدود كل موديل في الملف. الطول على محور `Z`، العرض على محور `X`، الارتفاع على محور `Y`.
Measured from each model's bounds in the file. Length is along `Z`, width along `X`, height along `Y`.

| kind | الطول L | العرض W | الارتفاع H | قاعدة العجلات / wheelbase | عرض المسار / track | نصف قطر الكاوتش / tyre radius | عرض الكاوتش / tyre width | بطن العربية عن الأرض / body underside |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `compact` | 3.72 | 1.78 | 1.53 | 2.20 | 1.36 | 0.29 | 0.20 | 0.20 |
| `hatch` | 4.06 | 1.86 | 1.53 | 2.42 | 1.44 | 0.31 | 0.21 | 0.20 |
| `microbus` | 4.57 | 1.99 | 1.88 | 2.85 | 1.56 | 0.33 | 0.22 | 0.20 |
| `sedan` | 4.67 | 1.90 | 1.50 | 2.78 | 1.48 | 0.33 | 0.22 | 0.20 |
| `taxi` | 4.83 | 1.94 | 1.75 | 2.90 | 1.52 | 0.33 | 0.22 | 0.20 |
| `police` | 5.09 | 1.96 | 1.82 | 2.96 | 1.54 | 0.34 | 0.23 | 0.20 |
| `tuktuk` | 2.76 | 1.46 | 1.94 | 1.82 | 1.20 | 0.27 | 0.17 | 0.24 |

كل العربيات ليها نفس قاعدة الارتفاع: أقل نقطة في الكاوتش عند `y = 0` بالظبط، والبطن على 0.20 من الأرض.
Every car follows the same ground rule: the bottom of the tyre sits exactly at `y = 0`, and the body underside is 0.20 above the ground.

مثال الأبعاد التفصيلية للـ `sedan`: مركز العجلة الأمامية عند `(0.74, 0.33, 1.42)` والخلفية عند `(0.74, 0.33, -1.36)`.
Worked example, `sedan`: the front wheel centre is at `(0.74, 0.33, 1.42)` and the rear at `(0.74, 0.33, -1.36)`.

الـ `tuktuk` مختلف: عجلة قدام واحدة في النص عند `(0, 0.27, 1.03)` وعجلتين ورا على `x = ±0.60` و `z = -0.79`.
The `tuktuk` is different: one front wheel on the centre line at `(0, 0.27, 1.03)` and two rear wheels at `x = ±0.60`, `z = -0.79`.

### 1.3 العجلات / Wheels

الحقيقة دلوقتي: الكود مش بيلف العجلات ومش بيوجهها، لا في الأصل ولا في نسخة Unity. العجلة جزء ساكن من الموديل.
The truth right now: nothing spins or steers the wheels, not in the original and not in the Unity port. The wheels are static parts of the model.

بس كود Godot الأصلي بيدور على العجلات بالاسم عشان يظبط قعدة السواق: بياخد محور العجلة الأمامية ويحط السواق قبله بـ 1.33 متر. يعني الأسماء دي مستخدمة فعلاً.
But the original Godot code does find the wheels by name to seat the driver: it takes the front axle and puts the driver 1.33 m behind it. So the names are in use.

المطلوب من الموديل:
Required from the model:

- كل عجلة تبقى `Mesh` منفصل، اسمه فيه `wheel`، والاسم الكامل يكون `<model>_wheel_fl`, `<model>_wheel_fr`, `<model>_wheel_rl`, `<model>_wheel_rr` زي الموجود دلوقتي.
  Each wheel is a separate mesh whose name contains `wheel`, full names `<model>_wheel_fl`, `_wheel_fr`, `_wheel_rl`, `_wheel_rr`, exactly as the current files have.
- نقطة الأصل بتاعة كل عجلة (pivot) تكون في مركز الجنط بالظبط، مش في الأرض ولا في جنب العربية.
  Each wheel's pivot sits at the centre of the hub, not on the ground and not at the side of the car.
- محور الدوران يكون `X` (العجلة تلف حوالين نفسها)، والكاوتش في مستوى `YZ`.
  The spin axis is `X` (the wheel rolls about itself), with the tyre in the `YZ` plane.
- الكاوتش والجنط والطاسة والمساعدين ممكن يبقوا جوّه نفس الـ mesh بتاع العجلة، المهم الـ pivot.
  Tyre, rim, hubcap and brake can all live inside that one wheel mesh; the pivot is what matters.

لو الـ pivot غلط، أول ما نضيف دوران العجلة هتلف حوالين نقطة غلط وتطلع من العربية.
If the pivot is wrong, the day wheel spin is added the wheel will rotate about the wrong point and leave the car.

### 1.4 أسماء المواد / Material names

الكود بيدور على اسم المادة كنص، حرف صغير، وأي جزء من الاسم بيكفي. يعني `1990s-sedan_body_pbr` شغالة لأن فيها `body_pbr`.
The code matches material names as lowercase substrings, so any name containing the key works. `1990s-sedan_body_pbr` matches because it contains `body_pbr`.

| المفتاح في الاسم / name key | اللي الكود بيعمله / what the code does | لازم يكون موجود؟ |
| --- | --- | --- |
| `body_pbr` أو `_paint` | ده اللي بيتصبغ بلون العربية وقت التشغيل. اللون = لون اللوحة مخلوط بـ 8% رملي، ولمعان 0.4، معدن 0.28 / this is the panel that gets the car's paint at runtime: the palette colour mixed 8% toward sand, gloss 0.4, metallic 0.28 | **إجباري** / **required** |
| `body_black` | بيتحول لـ `(0.11, 0.11, 0.12)` ولمعان 0.55 ومعدن 0.35 / forced to near black, gloss 0.55, metallic 0.35 | مستحسن / recommended |
| `glass` | أزرق شفاف `(0.3, 0.36, 0.38)` شفافية 0.2، لمعان 0.08، معدن 0.35 / translucent blue-grey, alpha 0.2, gloss 0.08, metallic 0.35 | **إجباري** / **required** |
| `glow` أو `lightbar` | إضاءة ذاتية `(1.0, 0.9, 0.55)` / emissive warm white | مستحسن / recommended |
| `trim_white` | في التاكسي بس بيتحول لأسود `(0.07, 0.07, 0.08)` عشان الشريط الأبيض يبان / taxi only, forced to near black so the white band reads | للتاكسي / taxi |
| `tire` | لمعان 0.05 / gloss 0.05 | مستحسن / recommended |

أي مادة تانية (`rim_x`, `hubcap_x`, `chrome_x`, `trim_charcoal_x`) الكود مش بيلمسها، وبتفضل زي ما هي في الملف.
Any other material (`rim_x`, `hubcap_x`, `chrome_x`, `trim_charcoal_x`) is left exactly as authored.

الموديل الحالي فيه من 17 لـ 22 مادة للعربية الواحدة، وخمس صور. ده كتير على الموبايل، والأربع مواد الأساسية (`body_pbr`, `glass`, `tire`, `lights`) كفاية.
The current models carry 17 to 22 materials and 5 textures each. That is a lot for the phone; the four that matter are `body_pbr`, `glass`, `tire` and the lights.

### 1.5 الاتجاه والأصل / Facing and origin

- العربية بتبص على `+Z`. الكود بيلفها 180 درجة لما تمشي في الاتجاه التاني، فالاتجاه الأساسي لازم يكون `+Z`.
  A car faces `+Z`. The code rotates it 180 degrees to drive the other way, so `+Z` is the front.
- نقطة الأصل في نص العربية عرضياً، وبين العجلتين، وعند مستوى الأرض (`y = 0` عند أقل نقطة في الكاوتش).
  The origin is on the centre line, between the wheels, at ground level (`y = 0` at the bottom of the tyre).
- اللعبة بتقيس حدود الموديل وترفعه لفوق عشان أقل نقطة تلمس الأرض، فلو الأصل بعيد مش كارثة، بس سيبها صح.
  The game measures the model's bounds and lifts it so the lowest point sits on the ground, so a shifted origin is survivable but still wrong.

**تحذير الاتجاهات:** الأصل Godot بيمشي على `-Z`، ونسخة Unity بتحول الإحداثيات بـ `(x, y, -z)`. يعني أي تفصيلة غير متماثلة في العربية (فتحة بنزين على جنب، مراية) هتظهر معكوسة. خلي العربية متماثلة أو متعملش تفاصيل جنب واحد.
**Handedness warning:** the Godot original drives along `-Z` and the Unity port converts coordinates with `(x, y, -z)`. Anything asymmetric on the car (a fuel cap on one side, a single mirror) will appear mirrored. Keep the body symmetric or do not put one-sided detail on it.

### 1.6 الميزانية / Budget

- مثلثات: من 8,000 لـ 15,000 للعربية. اللي عندنا دلوقتي 12,000 لـ 20,000 وهي شغالة، بس مش محتاجين أكتر.
  Triangles: 8,000 to 15,000 per car. The current set is 12,000 to 20,000 and runs, but nothing needs more.
- مواد: 4 كتير كفاية (`body_pbr`, `glass`, `tire`, `lights`).
  Materials: 4 is plenty (`body_pbr`, `glass`, `tire`, `lights`).
- صور: صورة واحدة للبودي 1024×1024 (لون) وواحدة نرمال 1024 لو عايز، والكاوتش 512. مش أكتر.
  Textures: one 1024 x 1024 body albedo, one 1024 normal if wanted, 512 for the tyres. No more.
- **من غير صالون:** الكاميرا بره العربية دايماً، والسواق موديل شخصية بيتحط جوّه. اعمل الصالون صندوق غامق بسيط وسيبه فاضي، ومتحطش تفاصيل داخلية.
  **No interior:** the camera is always outside and the driver is a separate character model placed inside. Model the cabin as a simple dark box and leave it empty.

### 1.7 الألوان / Palette

الألوان دي بتتضرب في صورة البودي، فلو الصورة نفسها ملوّنة جامد اللون بيطلع وسخ. خلي البودي فاتح ومحايد.
The paint multiplies the body texture, so a strongly coloured body texture muddies the result. Keep the body light and neutral.

| الحالة / case | اللون / colour (RGB 0-1) |
| --- | --- |
| الشارع / traffic | `(0.95, 0.95, 0.93)` أبيض، `(0.62, 0.64, 0.66)` فضي، `(0.85, 0.78, 0.6)` رملي، `(0.42, 0.09, 0.08)` أحمر غامق، `(0.13, 0.13, 0.14)` أسود، `(0.16, 0.2, 0.3)` كحلي |
| التاكسي / taxi | أبيض `(0.96, 0.96, 0.94)` في الشارع، وأصفر `(0.93, 0.82, 0.18)` لما اللاعب يطلبه |
| الشرطة / police | أبيض `(0.96, 0.96, 0.95)`، والإضاءة الحمرا والزرقا بتتضاف من الكود فوق السقف |
| الميكروباص / microbus | أبيض مائل للرمادي `(0.93, 0.93, 0.9)` |
| التوك توك / tuktuk | أحمر `(0.55, 0.1, 0.09)` أو أزرق `(0.15, 0.3, 0.5)` |

---

## 2. الشخصيات / Characters

### 2.1 الهيكل وأسماء العظام / Skeleton and bone names

دي أهم نقطة في الورقة كلها. النسخة اللي عندنا مش أسماء Mixamo القياسية، معاها بادئة رقم.
This is the most important point in the document. Our files do not carry the textbook Mixamo names; they carry a numeric prefix.

اللي في ملفاتنا فعلاً:
What is actually in our files:

| الموديل / model | بادئة العظام / bone prefix | مثال / example |
| --- | --- | --- |
| اللاعب `Jg` وحركة المشي `A_Walk` | `mixamorig9:` | `mixamorig9:Hips` |
| `Kate`, `Alex`, `Remy` | `mixamorig:` | `mixamorig:Hips` |
| `Megan` | `mixamorig2:` | `mixamorig2:Hips` |
| العامة `casual_hoodie`, `punk`, `worker`, `suit`, `casual_2` | من غير بادئة، وأسماء مختلفة / no prefix, different names | `Hips`, `UpperArm.L` |

الكود بياخد اسم العظمة، ويشيل أي حاجة قبل النقطتين، ويطابق بالاسم الباقي. يعني `mixamorig9:Hips` و `mixamorig:Hips` و `Hips` كلهم بيتطابقوا. أي بادئة مقبولة، بس الجزء اللي بعد النقطتين لازم يكون بالحرف من القايمة دي.
The code takes each bone name, drops everything before the colon, and matches on the rest. `mixamorig9:Hips`, `mixamorig:Hips` and `Hips` all match. Any prefix is fine; the part after the colon must match this list exactly.

الـ 65 عظمة اللي حركة المشي بتستهدفهم (بدون البادئة):
The 65 bones the walk retarget targets (prefix removed):

```
Hips, Spine, Spine1, Spine2, Neck, Head, HeadTop_End,
LeftShoulder, LeftArm, LeftForeArm, LeftHand,
LeftHandThumb1..4, LeftHandIndex1..4, LeftHandMiddle1..4, LeftHandRing1..4, LeftHandPinky1..4,
RightShoulder, RightArm, RightForeArm, RightHand,
RightHandThumb1..4, RightHandIndex1..4, RightHandMiddle1..4, RightHandRing1..4, RightHandPinky1..4,
LeftUpLeg, LeftLeg, LeftFoot, LeftToeBase, LeftToe_End,
RightUpLeg, RightLeg, RightFoot, RightToeBase, RightToe_End
```

ملحوظة: العظام اللي مش موجودة في الموديل بتتخطى بهدوء، فالشخصية بتتحرك ناقصة مش بتقع. بس ده بيبان.
A missing bone is skipped silently, so the character still moves, just wrongly. It shows.

### 2.2 الطول ونقطة الأصل / Height and origin

الطول مقيس من الملف، والأصل عند الرجلين.
Height measured from the file; the origin sits at the feet.

| الموديل / model | الطول في الملف / height in file | ملاحظة / note |
| --- | --- | --- |
| `Jg` (اللاعب / player) | 1.83 | بيتظبط تلقائياً على 1.78 عند التحميل / auto-scaled to 1.78 at load |
| `Kate` | 1.76 | بيتظبط على 1.58-1.68 عشوائي / scaled to 1.58-1.68 |
| `Megan` | 1.75 | نفس الكلام / same |
| `Alex` | 1.77 | بيتظبط على 1.68-1.84 / scaled to 1.68-1.84 |
| `Remy` | 3.79 | موديل بمقياس مختلف، بيتصغّر عند التحميل / authored at a different scale, shrunk at load |
| `casual_hoodie` | 1.87 | عامة الشارع / street crowd |
| `casual_2` | 1.86 | عامة / crowd |
| `punk` | 1.97 | عامة / crowd |
| `suit` | 1.86 | عامة / crowd |
| `worker` | 1.87 | عامة / crowd |

كلهم رجلهم على `y = 0`. اللعبة بتقيس حدود الموديل وترفعه، فلو الأصل مش عند الرجلين الشخصية مش هتغرق في الأرض، بس أي حاجة متدلّية (شنطة، كاب) هتبقى هي اللي واقفة على الأرض.
All of them have their feet at `y = 0`. The game measures bounds and lifts the model, so a misplaced origin will not sink the character, but anything hanging below the feet (a bag, a coat tail) becomes the thing standing on the ground.

### 2.3 الوضع الأساسي وعدد التأثيرات / Bind pose and influences

- الوضع الأساسي لازم يكون **T-pose**: الإيدين مفرودة أفقياً. `Jg`, `Kate`, `Megan`, `Alex` كلهم T-pose.
  The bind pose must be **T-pose**, arms horizontal. `Jg`, `Kate`, `Megan`, `Alex` are all T-pose.
- موديلات العامة عندنا **A-pose** (الإيد نازلة)، وبتستخدم حركة المشي بتاعتها هي، مش الحركة المستعارة. أي موديل جديد عايز الحركة المستعارة لازم يبقى T-pose.
  Our crowd models are in **A-pose** (arms down) and use their own walk clip instead of the borrowed one. A new model that should take the borrowed walk must be T-pose.
- التأثيرات: **4 عظام كحد أقصى لكل رأس** (أي `JOINTS_0` بس). الموديلات اللي عندنا من نوع Character Creator فيها 8 (`JOINTS_0` و `JOINTS_1`)، ويونتي بيرمي الزيادة في السكوت.
  Influences: **4 bones per vertex maximum** (`JOINTS_0` only). Our Character Creator models carry 8 (`JOINTS_0` and `JOINTS_1`) and Unity silently drops the extra four.

### 2.4 المواد / Materials

ملابس الشخصيات مواد منفصلة بأسماء بتوصف اللون، ومفيش كود بيصبغ ملابس العامة دلوقتي، فاللي في الملف هو اللي بيظهر.
Character clothes are separate materials named after their colour. No code tints pedestrian clothes today, so what is in the file is what shows.

| الموديل / model | المواد / materials |
| --- | --- |
| العامة / crowd | `Skin`, `Purple`, `White`, `Red_Dark`, `Black`, `Worker_Yellow`, `Worker_Vest`, `LightBrown`, `DarkBrown`, `Grey`, `Hair`, `Eye`, `Eyebrows` |
| اللاعب `Jg` | `Ch06_body`, `Ch06_body1`, `Ch06_eyelashes` |
| `Kate` | `Ch21_body`, `Ch21_hair` |
| `Megan` | `Ch22_body`, `Ch22_hair` |
| `Alex` | `Ch18_Body` |
| `Remy` | `Shoesmat`, `Topmat`, `Bottommat`, `Hairmat`, `Bodymat`, `Eyelashmat` |

اسم `Skin` مهم: وش الشخصية لازم يبقى في مادة اسمها فيه `Skin` عشان يفضل زي ما هو لو حبينا نصبغ الهدوم بعدين.
The name `Skin` matters: the face should live in a material whose name contains `Skin`, so clothing tinting can be added later without touching the face.

### 2.5 الميزانية / Budget

- العامة اللي عندنا 5,200 لـ 7,700 مثلث للشخصية، وده الميزان الصح.
  Our crowd models are 5,200 to 7,700 triangles each, and that is the right budget.
- الشخصيات المسمّاة 35,000 لـ 59,000 مثلث، يعني 6 لـ 10 أضعاف. تقيلة على الموبايل ومش محتاجة كل ده.
  The named characters are 35,000 to 59,000 triangles, six to ten times heavier, and do not need to be.
- المطلوب: **8,000 مثلث** للشخصية العامة، **12,000** للاعب.
  Target: **8,000** triangles for a pedestrian, **12,000** for the player.
- الصور: أطلس واحد **1024×1024 لكل شخصية**، وبلاش أطلس مشترك بين كذا شخصية. الأطلس المشترك بيوحّد المواد ويخلي صبغ الهدوم مستحيل بعدين، وبيكبّر الذاكرة أكتر من ما بيوفّر.
  Textures: one **1024 x 1024 atlas per character**, never one shared atlas across characters. A shared atlas merges materials, makes later clothing tinting impossible, and costs more memory than it saves.

### 2.6 اللي الحركة محتاجاه من الهيكل / What the animation needs from the rig

المشي مش بيتصدّر مع كل موديل. في ملف واحد `A_Walk.glb` بيتعاد تركيبه على كل شخصية وقت التحميل.
The walk is not shipped with each model. One file, `A_Walk.glb`, is retargeted onto every character at load.

التركيب ده بيعمل حاجتين بس: بيطابق أسماء العظام (بعد شيل البادئة)، وبياخد **الدوران بس** ويرمي الحركة الأمامية، فالمشي بيمشي في مكانه.
The retarget does exactly two things: it matches bone names after dropping the prefix, and it copies **rotation curves only**, discarding position, so the walk plays in place.

يعني المطلوب من الريج:
So the rig has to give it:

- أسماء العظام زي القايمة فوق، بنفس الترتيب الهرمي المتوقع (الحوض أصل الظهر، الظهر أصل الرقبة، إلخ).
  The bone names above, in the usual hierarchy (hips to spine to neck, and so on).
- T-pose في الوضع الأساسي.
  A T-pose bind.
- مفيش حركة جذر (root motion) في الموديل.
  No root motion baked into the model.
- مفيش سكيل على الـ root node نفسه.
  No scale on the root node.

### 2.7 التصدير / Export

- وحدة واحدة = متر واحد. مفيش سكيل.
  One unit = one metre. No scale.
- `Y` لفوق، والوش على `+Z`.
  `Y` up, facing `+Z`.
- الأصل عند الرجلين في النص.
  Origin at the feet, on the centre line.
- ملف `.glb` أو `.gltf`، مفيش نصوص أو كاميرات جوّه.
  `.glb` or `.gltf`, with no cameras or lights inside.
- التحذير نفسه بتاع العربيات: التحويل من Godot لـ Unity بيقلب `Z`، فأي تفصيلة على جنب واحد هتظهر معكوسة.
  Same handedness warning as the cars: the Godot to Unity conversion flips `Z`, so any one-sided detail appears mirrored.

---

## 3. إيه اللي بيبوظ لو ده غلط / What breaks if this is wrong

الجدول ده أهم جزء في الورقة، وهو اللي بيتقرا الأول.
This table is the part that gets read first.

| الغلط / the mistake | اللي بيحصل / what you see | الإصلاح / the fix |
| --- | --- | --- |
| أسماء عظام مش من القايمة، أو البادئة اتشالت من النص بدل النقطتين / bone names not in the list, or a prefix removed from the wrong place | الشخصية بتفضل واقفة أو بتزحف من غير مشي، أو نص الجسم بيتحرك ونصه لأ / the character stands still or slides, or half the body moves and half does not | سمّي العظام بالاسم اللي بعد النقطتين بالحرف / name the bones exactly as the list after the colon |
| الجسم متعمول A-pose والحركة مستعارة / A-pose bind with a borrowed walk | الكتفين بيتلوا والتقاطع بيبان في الحركة / shoulders twist and the arms clip through the body | اعمل الريج T-pose / rig in T-pose |
| أكتر من 4 تأثيرات للرأس / more than 4 influences per vertex | تقطيع في الجسم، دراعات بتنهار، الوش بيتشوه / skinning tears, arms collapse, the face distorts | حد أقصى 4، أو صدّر `JOINTS_0` بس / cap at 4, export `JOINTS_0` only |
| الأصل مش عند الرجلين وفيه حاجة متدلية تحت / origin not at the feet with something hanging below | الشخصية واقفة على الشنطة أو الكاب، أو عايمة / the character stands on the bag or floats | الأصل بين الرجلين عند الأرض، ومفيش حاجة تحتهم / origin between the feet on the ground, nothing below them |
| الوش على `-Z` بدل `+Z` / facing `-Z` instead of `+Z` | الشخصية بتمشي ورا بعضها أو بضهرها للطريق / characters walk backwards or sideways | لف الموديل 180 قبل التصدير / rotate the model 180 before export |
| مادة البودي مش فيها `body_pbr` ولا `_paint` / the body material lacks `body_pbr` or `_paint` | كل العربيات بنفس اللون، اللوحة مش بتتطبق / every car is the same colour and the palette does nothing | سمّيها `<model>_body_pbr` / name it `<model>_body_pbr` |
| مادة الزجاج مش فيها `glass` / the glass material lacks `glass` | الشبابيك سودا مصمتة / the windows are solid black | سمّيها `<model>_window_glass_x` / name it `<model>_window_glass_x` |
| العجلة متعمولة مع البودي في mesh واحد، أو الـ pivot في الأرض / wheel merged into the body, or its pivot on the ground | مش هيبان دلوقتي، وأول ما نضيف دوران هتلف حوالين نقطة غلط وتطلع من العربية / nothing shows today, but the day spin is added the wheel leaves the car | كل عجلة mesh منفصل، pivot في مركز الجنط / each wheel its own mesh, pivot at the hub centre |
| مقاس غلط (سنتيمتر بدل متر) / wrong scale, centimetres instead of metres | العربية بتبان لعبة أطفال جانب المبنى / the car looks like a toy next to the buildings | متر = وحدة واحدة / one unit = one metre |
| مادة واحدة لكل حاجة على العربية / one material for the whole car | الصبغة بتلوّن الكاوتش والشبابيك مع البودي / the paint colours the tyres and the glass along with the body | بودي وجزاز وكاوتش وإضاءة، 4 مواد / body, glass, tyre, lights: 4 materials |

---

*تم كتابة الورقة دي من الكود والملفات: `main.gd`, `Car.cs`, `SceneSetup.cs`, `MissionSystem.cs`, وموديلات `Assets/Game/v2` و `Assets/Game/h` و `Assets/Game/james` و `Assets/Game/c/c`. كل رقم فيها مقيس، مفيش رقم بالتقدير.*
*Written from the code and the files: `main.gd`, `Car.cs`, `SceneSetup.cs`, `MissionSystem.cs`, and the models in `Assets/Game/v2`, `Assets/Game/h`, `Assets/Game/james` and `Assets/Game/c/c`. Every number here is measured, none estimated.*
