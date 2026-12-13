# Final Project EAS: Outpost-13 Workshop

Mata kuliah Grafika Komputer (EF234504), Departemen Teknik Informatika ITS.
Scene 3D interaktif di **Unity URP**: material PBR, dua kondisi lighting, post-processing, interaksi,
Shader Graph, VFX, dan optimasi terukur.

![Gerbang dan jalur, Day](docs/img/day_wide.jpg)

| Luaran | Tautan |
| --- | --- |
| Build Windows / Linux | _isi setelah diunggah_ |
| Video demo (3–5 menit) | _isi setelah direkam_ |

|              |                                                                             |
| ------------ | --------------------------------------------------------------------------- |
| **Kelompok** | Kelompok 1                                                                  |
| **Anggota**  | Frenaldy Bestabba Hasugian (5025241156) · Himawan Rakha Bhadra (5025241028) |
| **Engine**   | Unity 6 (6000.0 LTS atau lebih baru) + Universal Render Pipeline 17         |
| **Scene**    | `Assets/EAS/Scenes/EAS_Day.unity` dan `Assets/EAS/Scenes/EAS_Night.unity`   |

### Pembagian pekerjaan

> Usulan pembagian. Sesuaikan dengan pembagian yang sebenarnya sebelum dikumpulkan.

| Anggota                                 | Bagian                                                                                                      | Berkas                                                                                             |
| --------------------------------------- | ----------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------- |
| Himawan Rakha Bhadra (5025241028)       | Model Blender (13 prop), konversi Sci-Fi Crate & Metal Toolbox ke FBX, texture PBR procedural, material URP | `blender/build_eas_props.py`, `tools/make_textures.py`, `Assets/EAS/Models`, `Assets/EAS/Textures` |
| Frenaldy Bestabba Hasugian (5025241156) | Player controller, interaksi, HUD, kamera, post-processing, eksperimen Inspector, builder scene Day/Night   | `Assets/EAS/Scripts/Runtime/*`, `Assets/EAS/Scripts/Editor/*`                                      |
| _isi: siapa_                            | Shader Graph, VFX, hologram, optimasi, benchmark, build                                                     | `tools/make_shadergraphs.py`, `Assets/EAS/Shaders`, `Scripts/Runtime/{HologramReveal,OptimizationToggle,Benchmark}.cs` |

---

## 1. Konsep scene

**Outpost-13 Workshop**: bengkel kecil di pos terdepan bertema sci-fi industrial. Player mulai di luar
pagar, berjalan di jalur paving melewati gerbang bertuliskan _OUTPOST-13_, diterangi deretan lampu
jalan, lalu masuk melalui pintu ke dalam workshop. Di dalam ada meja kerja kayu, rak logam, peti kargo,
terminal kontrol dengan layar menyala, dan _Paint Booth_ berisi hover pod di bawah spot light.

Jalur eksplorasi:

```
 spawn (z -16.5) ─► gerbang & papan nama ─► jalur paving + 3 lampu jalan ─► plaza depan
   ─► pintu (interaksi) ─► saklar lampu ─► Paint Booth (tengah) ─► terminal & panel Day/Night
   ─► meja kerja + toolbox ─► rak & peti kargo
```

Komposisi: gerbang dan pintu workshop segaris di sumbu jalur (titik fokus dari spawn), pohon dan pagar
membingkai sisi kiri/kanan, jendela di tiga sisi memasukkan cahaya matahari ke interior, dan Paint Booth
menjadi titik fokus di tengah ruangan.

Dua suasana pencahayaan dari layout yang sama:

|                            | **Day** (`EAS_Day`)                                                        | **Night** (`EAS_Night`)                                                    |
| -------------------------- | -------------------------------------------------------------------------- | -------------------------------------------------------------------------- |
| Main light                 | Matahari Directional, (46°, 22°), putih hangat, intensity 1.5, soft shadow | Bulan Directional, (38°, 160°), biru, intensity 0.22, shadow strength 0.65 |
| Skybox                     | Procedural, exposure 1.25                                                  | Procedural, exposure 0.09                                                  |
| Environment                | Trilight terang (langit biru, tanah hangat)                                | Trilight gelap kebiruan                                                    |
| Fog                        | Exponential², abu kebiruan, 0.006                                          | Exponential², biru tua, 0.018                                              |
| Lampu jalan & papan nama   | Mati (material emission off)                                               | Menyala (Spot warm + emission)                                             |
| Lampu plafon & Paint Booth | Menyala (bisa di-toggle)                                                   | Menyala (bisa di-toggle)                                                   |
| Volume profile             | `VP_Day`                                                                   | `VP_Night`                                                                 |

---

## 2. Menjalankan project

**Menjalankan build** (tanpa Unity): ekstrak zip, lalu jalankan `Outpost13.exe` (Windows) atau
`./Outpost13.x86_64` (Linux).

**Ubuntu 26.04:** Unity 6000.0 masih mencari `libxml2.so.2`, sedangkan sistem hanya punya `.so.16`,
sehingga Editor tidak mau start. Salinan dari snap `mesa-2404` bisa dipakai tanpa `sudo`:

```bash
C=~/.local/lib/unity-compat; S=/snap/mesa-2404/current/usr/lib/x86_64-linux-gnu; mkdir -p $C
ln -sf $S/libxml2.so.2 $S/libicuuc.so.74 $S/libicudata.so.74 $C/
LD_LIBRARY_PATH=$C unityhub
```

**Membuka source di Editor:**

1. Unity Hub → **Add → Add project from disk** → pilih folder `EAS/`. Buka dengan Unity 6.
   (Jika versi editor berbeda dari `ProjectVersion.txt`, pilih versi Unity 6 yang terpasang.)
   Bila muncul dialog _enable the new Input System backends_, pilih **Yes** (script mendukung
   Input System maupun Input Manager lama).
2. Tunggu import selesai, lalu jalankan menu **EAS → 1. Build Everything**. Builder akan:
   - membuat/memakai URP asset (HDR, soft shadow, additional light shadow, MSAA 4x) dan menambahkan
     renderer feature **Screen Space Ambient Occlusion**;
   - membuat material, volume profile, prefab, lalu scene `EAS_Day` dan `EAS_Night`
     (keduanya didaftarkan ke Build Settings).
3. Jalankan **EAS → 3. Bake Lighting Day & Night** untuk baked/mixed lighting (lightmap, shadowmask,
   light probe, reflection probe).
4. Buka `EAS_Day` lalu tekan **Play**.

Alternatif: buat project baru dari template **Universal 3D**, salin folder `Assets/EAS`, lalu lanjut dari
langkah 2. Builder mendeteksi URP asset dari template dan hanya menyetel ulang parameternya.

Membuat ulang aset sumber (opsional, sudah tersedia di repo):

```bash
npm run build:eas:textures   # python EAS/tools/make_textures.py
npm run build:eas:props      # Blender 4.2+ (diuji dengan Blender 5.3)
```

Setelah Unity membuka project untuk pertama kali, commit juga file `.meta` agar GUID aset konsisten
untuk anggota lain.

### Kontrol

| Tombol          | Fungsi                                                  |
| --------------- | ------------------------------------------------------- |
| W A S D / panah | bergerak                                                |
| Mouse           | arah pandang (first-person)                             |
| Shift           | lari                                                    |
| Space           | lompat                                                  |
| **E**           | interaksi dengan objek di tengah layar                  |
| N               | ganti suasana Day ↔ Night (posisi player dipertahankan) |
| P               | post-processing ON/OFF (sudut kamera tetap)             |
| O               | Screen Space Ambient Occlusion ON/OFF                   |
| C               | ganti sudut kamera (5 shot + kembali ke player)         |
| 1 – 4           | eksperimen parameter A/B; 0 = kembali ke nilai awal     |
| K               | optimasi Before ↔ After (lihat bagian 11)               |
| H               | sembunyikan/tampilkan petunjuk                          |
| Esc             | lepas kursor; klik kiri untuk mengunci lagi             |

Petunjuk kontrol, prompt interaksi (`[E] Buka pintu — Pintu Workshop`), status scene, dan panel
eksperimen tampil di HUD.

---

## 3. Aset dan penyusunan scene

### Asal aset

| Aset                                                                                                                          | Asal                                                                          | Kontribusi kelompok                                              |
| ----------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------- | ---------------------------------------------------------------- |
| Workbench, LampPost, CeilingLamp, Terminal, Shelf, Barrel, WoodCrate, Tree, FencePanel, Signboard, HoverPod, Door, WallSwitch | **Buatan kelompok** di Blender, prosedural lewat `blender/build_eas_props.py` | Modelling, pivot, UV meter, ekspor FBX                           |
| Sci-Fi Crate                                                                                                                  | **Buatan kelompok** (Pertemuan 9 modelling, Pertemuan 10 UV & PBR)            | Diskalakan 0,3x, pivot dipindah, dikonversi glTF → FBX           |
| Metal Toolbox                                                                                                                 | **Eksternal**, [Poly Haven](https://polyhaven.com/a/metal_toolbox), CC0       | Material PBR disusun ulang untuk URP (paket metallic/smoothness) |
| Texture kayu, batu, beton, pelat logam, rumput, layar, papan nama                                                             | **Buatan kelompok**, procedural (`tools/make_textures.py`)                    | Base color, normal, metallic-smoothness, tileable                |

![Prop Blender buatan kelompok](docs/img/props_lineup.png)

_Render preview Blender (warna preview; material final dipasang di Unity)._

### Pemeriksaan hasil import

| Aspek     | Penanganan                                                                                                                                                                                 | Cara cek di Unity                                                                      |
| --------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | -------------------------------------------------------------------------------------- |
| Scale     | Model dibuat dalam meter; FBX diekspor dengan _Apply Scalings: FBX All_ + _Apply Transform_, sehingga Scale = 1. Sci-Fi Crate asli 4 m diperkecil 0,3x (1,24 × 0,9 × 0,97 m).              | Bandingkan dengan player (CharacterController tinggi 1,8 m); meja 0,92 m, pintu 2,3 m. |
| Orientasi | Forward −Z, Up Y. Arah depan tiap prop ditandai empty `*_Front`; builder memutar prop berdasarkan empty ini sehingga tidak bergantung konversi sumbu.                                      | Rotation instance di Inspector hanya berisi yaw.                                       |
| Pivot     | Tengah-bawah (menempel lantai). Pintu: di engsel. Lampu plafon: di titik gantung. Saklar: tengah pelat.                                                                                    | Lihat gizmo pivot (mode _Pivot_, bukan _Center_).                                      |
| Normal    | Flat untuk hard-surface, smooth untuk silinder/bola; normal diekspor per face (_Smoothing: Face_).                                                                                         | Shading tanpa bercak hitam / sisi terbalik.                                            |
| UV        | Box projection 1 UV = 1 m, jadi ukuran pola texture sama di semua objek. Layar & papan nama memakai UV 0..1. UV2 lightmap dibuat Unity (_Generate Lightmap UVs_, diatur `EASImportRules`). | Texture kayu/batu tidak melar; tidak ada artefak lightmap.                             |

Aturan import (normal map, sRGB off untuk map data, lightmap UV, material tidak diimport) diterapkan
otomatis oleh `Assets/EAS/Scripts/Editor/EASImportRules.cs`.

### Hierarchy & folder

```
EAS_Day / EAS_Night
├─ Environment        Ground, Path, Plaza, Workshop Building (lantai, dinding berjendela, atap), World Bounds
├─ Props              Gate & Sign, Lamp Posts, Trees, Fence, Yard Storage, Workshop Interior
├─ Interactables      Door, Terminal, HoverPod, Saklar Lampu, Panel Day-Night
├─ Lighting           Sun/Moon, Ceiling Lamps, Paint Booth Spot, Light Probe Group, Reflection Probe
├─ PostProcessing     Global Volume, DoF Volume
├─ Cameras            Shot Camera, Shot Points
├─ Systems            GameSystems (HUD, AmbienceSwitcher, PostFxToggle, CameraShots, ExperimentBench)
└─ Player             (prefab P_Player)

Assets/EAS/
├─ Materials   M_*            Models     *.fbx            Prefabs   P_*.prefab
├─ Scenes      EAS_Day/Night  Scripts    Runtime, Editor  Settings  URP, VP_*, LS_*.lighting
└─ Textures    T_*
```

Objek berulang memakai **prefab**: lampu jalan (5), pohon (15, skala & rotasi acak), pagar (10),
lampu plafon (4), rak (3), peti kayu (5), Sci-Fi Crate (3), toolbox (2), barel (4), saklar (2), player.

Collider: lantai, tanah, setiap segmen dinding, atap, semua prop (Box/Capsule), pintu (ikut berputar),
dan dinding tak terlihat di batas dunia. Player memakai CharacterController sehingga tidak menembus objek.

---

## 4. Material dan texturing

Material permukaan memakai shader **Universal Render Pipeline/Lit** (workflow Metallic); strip cyan
dan hologram memakai Shader Graph buatan sendiri (bagian 9).

| Material         | Karakter               | Base Color               | Metallic  | Smoothness             | Normal                           | Tiling           |
| ---------------- | ---------------------- | ------------------------ | --------- | ---------------------- | -------------------------------- | ---------------- |
| `M_Wood`         | kayu papan             | `T_Wood_BaseColor`       | 0 (map R) | map A 0,25–0,45        | `T_Wood_Normal` 1.0              | 1 tile / m       |
| `M_Stone`        | batu blok 0,5 × 0,25 m | `T_Stone_BaseColor`      | 0         | map A 0,08–0,2 (kasar) | `T_Stone_Normal` 1.2             | 1 / m            |
| `M_Concrete`     | paving beton 0,5 m     | `T_Concrete_BaseColor`   | 0         | map A ~0,2             | `T_Concrete_Normal` 1.0          | 1 / m            |
| `M_MetalPlate`   | pelat logam bermotif   | `T_MetalPlate_BaseColor` | 1 (map)   | map A 0,4–0,7          | `T_MetalPlate_Normal` 0.8        | 1 / m            |
| `M_Grass`        | rumput & tanah         | `T_Grass_BaseColor`      | 0         | map A 0,05–0,15        | `T_Grass_Normal` 0.8             | 0,5 (2 m / tile) |
| `M_Metal_Steel`  | baja tiang & rangka    | (0.78, 0.79, 0.80)       | 1         | 0.72                   | –                                | –                |
| `M_Pod_Paint`    | cat body hover pod     | (0.92, 0.92, 0.92)       | 0.5       | 0.8                    | –                                | –                |
| `M_SciFiCrate`   | aset PBR P10           | `T_SciFiCrate_BaseColor` | map       | map (1 − roughness)    | `T_SciFiCrate_Normal`            | UV atlas         |
| `M_MetalToolbox` | aset Poly Haven        | `T_Toolbox_BaseColor`    | map       | map (1 − roughness)    | `T_Toolbox_Normal` (OpenGL) + AO | UV asli          |

Catatan PBR:

- URP Lit membaca **Metallic dari channel R** dan **Smoothness dari channel A** pada satu texture,
  sedangkan aset (P10, Poly Haven) menyimpan _roughness_. `make_textures.py` membalik roughness
  (`smoothness = 1 − roughness`) lalu memaketkan keduanya ke `*_MetallicSmoothness.png`.
  Saat map dipasang, slider Smoothness menjadi **pengali** alpha map (diatur 1).
- Map data (normal, metallic-smoothness, AO) diimport **linear** (sRGB off); base color dan emission sRGB.
- Normal map memakai konvensi OpenGL (Y+), sesuai Unity, jadi normal Poly Haven `nor_gl` dipakai langsung.
- Wall/lantai dibangun dari box dengan UV world-space (meter), sehingga pola batu menyambung antar
  segmen dinding dan ukuran blok batu konsisten dengan skala bangunan.

### Material emission

| Material              | Dipakai pada                      | Emission                                | Sumber cahaya pendamping                       |
| --------------------- | --------------------------------- | --------------------------------------- | ---------------------------------------------- |
| `M_Emission_LampWarm` | bohlam lampu jalan & lampu plafon | (1, 0.78, 0.5) × 5 HDR                  | Spot Light (lampu jalan), Point Light (plafon) |
| `M_Emission_Screen`   | layar terminal                    | `T_Screen_Emission` × 2.2               | Point Light cyan **Baked** di depan layar      |
| `M_Emission_Sign`     | papan nama OUTPOST-13             | `T_Sign_Emission` × 3, _Baked Emissive_ | Point Light oranye (Night)                     |
| `M_Emission_Cyan`     | strip pintu, ring hover pod       | (0.2, 0.85, 1) × 3                      | Spot Paint Booth                               |
| `M_Emission_LED`      | LED saklar                        | hijau/merah (diubah script)             | –                                              |

URP hanya mengaktifkan keyword `_EMISSION` bila flag GI material bernilai _Realtime_ atau _Baked
Emissive_. Karena itu builder memakai _Realtime Emissive_ (Realtime GI dimatikan, jadi tidak menambah
cahaya); dengan flag `None` layar, bohlam, dan LED tidak menyala.

Emission hanya membuat permukaan tampak bercahaya; objek sekitar baru ikut terang karena ada Light
pendamping (atau Baked Emissive pada papan nama setelah bake).

---

## 5. Lighting

| Light             | Tipe                                              | Mode         | Catatan                                      |
| ----------------- | ------------------------------------------------- | ------------ | -------------------------------------------- |
| Sun / Moon        | Directional                                       | **Mixed**    | Soft shadow, cascade 4, shadow distance 70 m |
| Lamp Post × 5     | Spot 100°, range 11, intensity 10, warm           | **Mixed**    | Hanya Night; shadow soft                     |
| Ceiling Lamp × 4  | Point, range 8, intensity 8                       | **Realtime** | Di-toggle saklar, soft shadow                |
| Paint Booth Spot  | Spot 55°, range 7, intensity 8 (Day) / 10 (Night) | **Realtime** | Warna ikut ColorChanger                      |
| Screen Fill Light | Point cyan, range 3, intensity 1.5                | **Baked**    | Hanya muncul setelah bake                    |
| Sign Light        | Point oranye, range 5                             | **Mixed**    | Hanya Night                                  |

Pengaturan bake (`Settings/LS_Day.lighting`, `LS_Night.lighting`): Baked GI on, Realtime GI off,
Mixed Lighting **Shadowmask**, Progressive GPU, 10 texel/unit, max lightmap 1024, 2 bounce, baked AO.
Objek lingkungan ditandai **Contribute GI** static; objek dinamis (player, pintu, hover pod, saklar)
diterangi **Light Probe Group** (153 probe). Interior memakai **Reflection Probe** baked dengan box projection.

### Percobaan baked / mixed lighting — panduan pengamatan

Lakukan di scene yang sama dengan sudut kamera tetap (mis. shot _3. Interior_ dan _2. Facade_), sebelum
dan sesudah **EAS → 3. Bake Lighting**:

1. **Baked**: sebelum bake, meja terminal tidak mendapat cahaya cyan sama sekali (light Baked tidak
   dihitung realtime). Sesudah bake, pantulan cyan muncul di meja dan lantai sekitar terminal.
2. **Mixed + indirect**: sesudah bake, dinding interior yang tidak terkena matahari langsung menjadi
   lebih terang karena bounce light (indirect) dari lantai yang terkena sinar jendela; sudut ruangan
   mendapat baked AO.
3. **Shadowmask**: bayangan statis (gedung, pohon) tetap tajam dan tidak berkedip saat kamera bergerak,
   sedangkan player dan pintu tetap punya bayangan realtime.
4. **Batasan**: matikan Spot lampu jalan (Mixed) saat Play — cahaya langsung hilang, tetapi indirect
   yang sudah tersimpan di lightmap tetap ada. Sebaliknya lampu plafon (Realtime) hilang total. Ini
   alasan Day dan Night dibuat sebagai **scene terpisah** dengan lightmap masing-masing; tombol N memuat
   scene lainnya, bukan mengubah lampu.

Tulis hasil pengamatan kelompok (waktu bake, ukuran lightmap, artefak yang muncul) di bagian ini setelah
bake dijalankan.

---

## 6. Post-processing dan kamera

Global Volume per suasana; post-processing aktif pada kamera player dan Shot Camera
(`Rendering → Post Processing`, anti-aliasing SMAA High).

| Override                           | `VP_Day`                                       | `VP_Night`                                                       | Tujuan                                             |
| ---------------------------------- | ---------------------------------------------- | ---------------------------------------------------------------- | -------------------------------------------------- |
| Tonemapping                        | ACES                                           | ACES                                                             | Mengompres HDR (emission, matahari) tanpa clipping |
| Color Adjustments                  | Post Exposure 0.15, Contrast 10, Saturation 10 | Post Exposure 0.5, Contrast 14, Saturation −8, filter biru tipis | Day segar; Night tetap terbaca tetapi dingin       |
| Bloom                              | Intensity 0.35, Threshold 1.1, Scatter 0.65    | Intensity 0.9, Threshold 0.95, Scatter 0.72, tint hangat         | Glow lampu tanpa menutupi detail                   |
| Vignette                           | 0.18                                           | 0.30                                                             | Mengarahkan mata ke tengah                         |
| White Balance                      | +4                                             | −8                                                               | Suhu warna suasana                                 |
| Depth of Field (`VP_DepthOfField`) | Bokeh, focal 55 mm, f/2.8                      | sama                                                             | Hanya aktif pada shot 4 dan 5                      |

**Ambient Occlusion**: renderer feature SSAO (Intensity 1.8, Radius 0.3, Direct Lighting Strength 0.35).
Toggle dengan **O** untuk membandingkan kontak kaki rak, barel, dan sudut dinding.

**Sudut kamera** (tombol **C**): 1. Wide gerbang & jalur · 2. Facade workshop · 3. Interior · 4. Close-up hover pod (DoF, fokus otomatis ke pod) · 5. Detail meja kerja (DoF, fokus ke toolbox).

**ON/OFF**: tekan **P** pada shot yang sama. OFF mematikan flag post-processing kamera, sehingga yang
terlihat adalah render HDR tanpa tonemapping (highlight lampu clipping, warna lebih datar).

---

## 7. Interaksi pengguna

| #   | Interaksi                     | Objek                                 | Feedback visual                                                                 |
| --- | ----------------------------- | ------------------------------------- | ------------------------------------------------------------------------------- |
| 1   | Menyalakan/mematikan lampu    | Saklar di samping pintu (dalam)       | 4 Point Light fade, emission lampu padam, tuas berputar, LED hijau/merah, toast |
| 2   | Membuka/menutup pintu         | Pintu workshop                        | Pintu berayun menjauhi player, collider ikut, strip berganti cyan/hijau         |
| 3   | Menampilkan informasi objek   | Terminal, Sci-Fi Crate, Metal Toolbox | Panel info di HUD, layar terminal makin terang                                  |
| 4   | Mengubah warna material       | Hover Pod (Paint Booth)               | Warna body berganti halus (6 warna), spot light ikut ber-tint                   |
| 5   | Mengganti suasana pencahayaan | Panel di dinding belakang / tombol N  | Memuat scene Day/Night di posisi yang sama                                      |

Prompt `[E] <aksi> — <nama objek>` muncul ketika crosshair mengarah ke objek dalam jarak interaksi
(`PlayerInteractor.interactDistance`, default 2,6 m).

---

## 8. Eksperimen parameter Inspector

Parameter script yang dibuka di Inspector lewat `[SerializeField]`:

- `FirstPersonController`: moveSpeed, sprintMultiplier, acceleration, jumpHeight, mouseSensitivity, invertY, pitchLimit, head bob
- `PlayerInteractor`: interactDistance, interactMask
- `Door`: openAngle, swingSpeed · `LightSwitch`: leverAngle, fadeTime · `ColorChanger`: palette, blendTime
- `ExperimentBench`: nilai A/B keempat eksperimen

Prosedur: satu parameter per perubahan, posisi kamera sama (pakai shot kamera tetap atau berdiri di
tanda yang sama), suasana sama. Komponen `ExperimentBench` (di `Systems/GameSystems`) menukar nilai
A/B dengan tombol 1–4, dan nilai aktifnya tampil di HUD, sehingga perbandingan bisa direkam tanpa
membuka Inspector. Untuk video, tunjukkan juga perubahan yang sama langsung di Inspector.

| #   | Kategori         | Parameter                         | Nilai A | Nilai B | Yang diamati                                                                                                                                | Nilai akhir & alasan                                                                                                       |
| --- | ---------------- | --------------------------------- | ------- | ------- | ------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------- |
| 1   | Script interaksi | `FirstPersonController.moveSpeed` | 3       | 6       | Waktu tempuh spawn → gerbang (~5 m): sekitar 1,7 s vs 0,8 s; pada 6 head bob terasa cepat dan sulit membidik objek interaksi                | **4**: cukup cepat untuk menjelajah area ±40 m, masih nyaman mengarahkan crosshair; sprint (×1,6 = 6,4 m/s) tetap tersedia |
| 2   | Material         | `M_Pod_Paint` Smoothness          | 0.2     | 0.8     | Pada 0.2 highlight spot melebar dan buram, body terlihat seperti cat doff; pada 0.8 highlight kecil dan tajam, pantulan lingkungan terlihat | **0.8**: memberi kesan cat mobil/hover pod mengilap dan memperjelas perubahan warna                                        |
| 3   | Lighting         | Paint Booth Spot `intensity`      | 4       | 16      | Pada 4 pod kurang menonjol dari lantai; pada 16 bagian atas pod & lantai jadi putih/terbakar dan bloom berlebih                             | **8** (Day) / **10** (Night): pod jadi titik fokus tanpa clipping                                                          |
| 4   | Post-processing  | Bloom Intensity                   | 0.2     | 1.5     | Pada 0.2 lampu & papan nama tidak terasa bercahaya; pada 1.5 halo menutupi tulisan OUTPOST-13 dan detail gelap                              | **0.35** (Day) / **0.9** (Night): glow terlihat, tulisan tetap terbaca                                                     |

Kolom _Yang diamati_ adalah efek yang diharapkan dari parameternya. Cocokkan dengan rekaman kelompok
dan perbarui bila hasilnya berbeda. Eksperimen tambahan yang bisa dicoba: Spot Angle lampu jalan
(60° vs 120°), Range lampu plafon (4 vs 10), Contrast (0 vs 30), Post Exposure (−0.5 vs 1), Metallic
`M_Metal_Steel` (0 vs 1), `interactDistance` (1.5 vs 4).

> Perubahan pada komponen scene saat Play Mode kembali setelah Stop. `ExperimentBench` juga
> mengembalikan Smoothness material asset saat keluar Play Mode. Masukkan ulang nilai akhir di
> **Edit Mode** agar tersimpan. Perubahan langsung pada material atau profile asset di Inspector
> tetap tersimpan, jadi periksa kembali aset setelah bereksperimen.

---

## 9. Shader Graph

Dua shader URP Unlit di `Assets/EAS/Shaders/`, dibuat oleh `tools/make_shadergraphs.py` (node disalin
dari sample bawaan paket Shader Graph, lalu disambung lewat script). Keduanya bisa dibuka dan diubah
di Shader Graph editor.

### SG_EmissionPulse (strip pintu dan ring hover pod)

```
Time × _PulseSpeed → Sine → Remap (−1..1 ke 0..1) → Lerp(_PulseMin, 1) → × _EmissionColor → Base Color
```

| Parameter        | Nilai | Fungsi                                  |
| ---------------- | ----- | --------------------------------------- |
| `_EmissionColor` | cyan HDR × 3 | warna; nilai > 1 ditangkap Bloom |
| `_PulseSpeed`    | 2.5   | kecepatan denyut                        |
| `_PulseMin`      | 0.25  | kecerahan terendah                      |

Nama `_EmissionColor` sama dengan URP Lit, sehingga script pintu tetap bisa mengubah warna strip
(cyan tertutup, hijau terbuka) lewat `MaterialPropertyBlock`.

### SG_Hologram (bola hologram di atas terminal)

Transparent, blend _additive_, dua sisi.

```
scanline = Sine(posisiY × _ScanDensity + Time × _ScanSpeed) → Remap (0.2..1)
rim      = Fresnel(2) + 0.15
dissolve = Step(_Dissolve, SimpleNoise(UV, 30))
Alpha    = scanline × rim × dissolve          Base Color = _Color
```

| Parameter      | Nilai | Fungsi                             |
| -------------- | ----- | ---------------------------------- |
| `_Color`       | cyan HDR | warna hologram                  |
| `_ScanDensity` | 120   | kerapatan garis (per meter)        |
| `_ScanSpeed`   | 3     | kecepatan garis bergerak           |
| `_Dissolve`    | 0–1   | 0 = utuh, 1 = hilang               |

**Terhubung dengan interaksi:** saat info terminal dibuka, `HologramReveal` menurunkan `_Dissolve`
dari 1 ke 0 selama 0,8 detik; saat ditutup, hologram larut kembali.

![Hologram](docs/img/hologram.jpg)

## 10. VFX (Particle System)

| Efek | Jenis | Pengaturan utama | Peran |
| --- | --- | --- | --- |
| `PS_Dust` | ambient | 30/detik, umur 8 s, noise 0.06 | debu di udara workshop |
| `PS_Fireflies` | ambient, hanya Night | 8/detik, noise 0.5 | menghidupkan halaman malam |
| `PS_Sparks` | event / burst | 120 partikel, gravity 0.6, stretched billboard | meletus saat warna hover pod diganti |

Material `URP/Particles/Unlit` additive dengan texture titik lembut bawaan Unity. Warna percikan
mengikuti warna cat yang baru.

![Percikan saat ganti warna](docs/img/vfx_sparks.jpg)

## 11. Optimasi dan evaluasi performa

**Target:** 60 FPS (16,7 ms) pada 1920×1080, laptop kelas RTX 4050.

### Tindakan optimasi

Di-toggle bersama dengan tombol **K** (`OptimizationToggle`):

| # | Tindakan | Before → After |
| - | -------- | -------------- |
| 1 | Shadow distance dan cascade | 70 m / 4 → 35 m / 2 |
| 2 | Resolusi shadow map (main dan additional) | 4096 → 2048 |
| 3 | MSAA (SMAA tetap aktif) | 4× → 2× |
| 4 | Culling: LODGroup untuk prop kecil (< 4% tinggi layar) + occlusion culling baked | mati → aktif |

Selalu aktif di kedua kondisi (tidak ikut dibandingkan): static batching, SRP Batcher, prefab dan
material yang dipakai ulang, mipmap, lightmap baked.

### Metode

Build Linux (development) dijalankan dengan `-benchmark` (`Benchmark.cs`): vsync mati, 1920×1080,
tiap scene × 7 sudut kamera × Before/After. Before dan After diukur **berselang-seling dua kali**
(masing-masing 3 s setelah warm-up 1,5 s) agar perubahan clock GPU atau beban laptop mengenai keduanya.
Data lengkap: [docs/benchmark.csv](docs/benchmark.csv).

Perangkat: Intel Core i7-13650HX, NVIDIA GeForce RTX 4050 Laptop, OpenGL Core, Ubuntu 26.04.

### Hasil (rata-rata 7 sudut kamera)

| Scene | Kondisi | Frame time | FPS | Batches | SetPass | Triangles | Shadow casters |
| ----- | ------- | ---------- | --- | ------- | ------- | --------- | -------------- |
| Day   | Before  | 3,36 ms | 298 | 236 | 122 | 227 rb | 457 |
| Day   | After   | 3,09 ms | 323 | 217 | 113 | 159 rb | 352 |
| Night | Before  | 3,44 ms | 290 | 239 | 123 | 203 rb | 405 |
| Night | After   | 3,19 ms | 314 | 235 | 120 | 162 rb | 378 |

**Pembacaan hasil**

- Frame time turun sekitar 8%, triangles turun 20–30%, shadow casters turun 7–23%.
- Manfaat terbesar ada pada sudut pandang luar ruang (player dan Wide: sampai −24% frame time),
  karena shadow distance dan culling paling berpengaruh di halaman yang luas. Di interior selisihnya
  kecil.
- Selisih sekitar ±4% pada satu shot berada dalam rentang noise pengukuran.
- Keempat tindakan diukur bersamaan, sehingga kontribusi masing-masing tidak dipisahkan.
- Target 60 FPS sudah terlampaui jauh bahkan sebelum optimasi; di GPU yang lebih lemah dampaknya
  belum diuji.
- **Dampak visual:** tidak terlihat pada perbandingan screenshot (selisih piksel 1–2%).

| Before | After |
| ------ | ----- |
| ![Before](docs/img/perf_before.jpg) | ![After](docs/img/perf_after.jpg) |

## 12. Build dan pengujian otomatis

| Menu | Fungsi |
| ---- | ------ |
| EAS → 5. Validasi scene & shader | shader graph ter-compile, emission aktif, partikel/hologram ada, tidak ada material rusak |
| EAS → 6. Build Player | build Linux (development) dan Windows ke `Builds/` |

Build Windows belum diuji di mesin Windows.

## 13. Sumber dan lisensi

| Aset | Sumber | Lisensi |
| ---- | ------ | ------- |
| 13 prop, Sci-Fi Crate, texture procedural | buatan kelompok | – |
| Metal Toolbox | [Poly Haven](https://polyhaven.com/a/metal_toolbox) | CC0 |
| Texture partikel `Default-Particle` | bawaan Unity | Unity Companion License |
| Template node Shader Graph | sample paket `com.unity.shadergraph` | Unity Companion License |

