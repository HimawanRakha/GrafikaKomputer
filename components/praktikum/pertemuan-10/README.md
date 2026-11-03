# Tugas 10 — UV-Mapped PBR Asset: Sci-Fi Crate

Mata kuliah Grafika Komputer (EF234504), Departemen Teknik Informatika ITS. Pertemuan 10 —
Blender Materials, UV & Texturing.

## Identitas kelompok

|              |                                                                    |
| ------------ | ------------------------------------------------------------------ |
| **Kelompok** | Kelompok 1                                                         |
| **Anggota**  | Frenaldy Bestabba Hasugian (5025241156) · Himawan Rakha Bhadra (5025241028) |
| **Asset**    | Sci-Fi Crate — `P10_Kelompok1_SciFiCrate.blend`                    |

### Pembagian tugas

| Anggota | Bagian | Berkas |
| --- | --- | --- |
| Frenaldy Bestabba Hasugian (5025241156) | Halaman portal React pertemuan 10: viewer Three.js PBR (mode Final / Checker / tiap map, toggle emission, crate ↔ model tambahan), panel kontrol, dokumentasi di portal | `Pertemuan10.tsx`, `PbrViewer.tsx`, `ViewerControls.tsx`, `InfoSection.tsx`, `webgl/viewer.js` |
| Himawan Rakha Bhadra (5025241028) | Workflow Blender: seam, unwrap, checker test, texel density dan packing, material PBR dan bake texture, tugas tambahan Poly Haven, screenshot | `blender/*.py`, `P10_Kelompok1_SciFiCrate.blend`, `textures/`, `screenshots/`, `extra/` |

## Nama dan deskripsi asset

**Sci-Fi Crate** — peti kargo 4 × 3 × 2.4 m dari Praktikum 9: body dengan 12 tepi membulat,
panel recessed depan/belakang dengan enam slat ventilasi, tutup terangkat berisi panel kaca,
handle U, panel samping oranye bersudut potong dengan rib, dan empat kaki. Di Praktikum 10 asset
ini mendapat UV layout dalam satu atlas 2048 × 2048 dan material PBR dari lima texture map:
cat biru semi-gloss yang terkelupas di tepi, panel samping oranye berivet, panel perforasi gelap,
logam pada handle/slat/kaki, dan garis cyan yang menyala di panel kaca tutup.

## Isi folder

```
P10_Kelompok1_SciFiCrate.blend   asset final, texture ditautkan relatif (//textures/…)
textures/                        crate_basecolor / roughness / metallic / normal / emission .png
screenshots/                     dokumentasi proses (daftar di bawah)
extra/                           tugas tambahan: Metal Toolbox (Poly Haven, CC0) + .blend + LICENSE.md
blender/build_pbr_crate.py       seluruh proses UV, material, bake, render, ekspor
blender/build_extra_pbr.py       tugas tambahan
blender/capture_ui.py            screenshot UI Blender (Edit Mode, UV Editor, Shader Editor)
webgl/viewer.js, *.tsx           halaman portal pertemuan 10
```

Struktur pengumpulan modul (`P10_Kelompok_NamaAsset.blend`, `textures/`, `screenshots/`,
`README.md`) ada langsung di folder ini.

## Cara membuat ulang

Script Blender memakai operator yang sama dengan shortcut-nya (shortcut ditulis di komentar).
Dengan Blender 4.2 LTS:

```bash
npm run build:blender:p10                       # blender ada di PATH
BLENDER=~/Tools/blender-4.2/blender npm run build:blender:p10
```

Screenshot UI butuh layar (bukan `-b`):

```bash
blender --factory-startup --window-geometry 0 0 1600 1000 \
  components/praktikum/pertemuan-10/P10_Kelompok1_SciFiCrate.blend \
  --python components/praktikum/pertemuan-10/blender/capture_ui.py -- crate
```

Portal: `npm run dev`, lalu buka <http://localhost:3000/pertemuan/pertemuan-10>.

<!-- STATS:START -->
## Strategi seam dan UV island

Seam ditentukan per part (aturan dan alasannya ada di komentar `build_pbr_crate.py`):

- **Body** — ke-12 tepi luarnya membulat dengan patch di 8 sudut, jadi tiap face ikut sisi kotak
  yang paling searah dengan normalnya, dan seam dipasang di batas antar sisi. Island: depan,
  belakang, kiri, kanan, atas (rim), bawah, bingkai tutup, panel kaca tutup, panel recessed
  depan/belakang, dan dinding recess sebagai island kecil.
- **Side_Panel** — pelat datar, dan permukaan atas rib bersama keempat dindingnya yang terlipat
  keluar seperti tutup kotak (seam di kaki dan sudut dinding).
- **Handle** — sisi depan dan belakang huruf U (datar), strip luar dan dalam yang terbuka lurus,
  dua tutup bawah tiang.
- **Vent_Slats, Foot_*** — sabuk yang dipotong satu edge, ditambah dua tutup.

**Seam awal** sengaja hanya memisahkan permukaan atas/bawah dari yang tegak, lalu tiap part di-unwrap
sendiri (Angle Based). Checker test (`04_checker_initial.png`) memperlihatkan dua masalah:

1. **Distortion** — sabuk depan-samping-belakang body, sabuk slat/foot, dan handle masih berupa
   cincin tertutup tanpa potongan, sehingga grid melengkung dan huruf meregang.
2. **Texel density tidak seragam** — tiap part mengisi kotak 0–1 sendiri, sehingga foot 0.5 m
   mendapat texture sebanyak body 4 m.

**Perbaikan**: seam tambahan (lihat di atas), unwrap ulang semua part bersama, *Average Islands
Scale*, density tiap object disamakan, island hero ×1.5, lalu *Pack Islands* ke satu
atlas (rotasi hanya kelipatan 90°, jadi tepi island tetap lurus terhadap sumbu U/V; arah huruf checker boleh berputar karena texture di-bake dari koordinat 3D, bukan dari arah UV).

| Part | Seam (edge) | Island | Distorsi sudut rata-rata (°) | Face terburuk (rasio luas) | Texel density (px/m @ 2048) |
| --- | --- | --- | --- | --- | --- |
| Crate_Body | 56 → 92 | 11 → 26 | 13.44 → 1.6 | 6.91 → 1.54 | 189 → 166 |
| Side_Panel | 4 → 8 | 2 → 2 | 15.84 → 0.0 | 1.29 → 1.0 | 871 → 137 |
| Handle | 14 → 32 | 2 → 6 | 12.7 → 0.0 | 3.06 → 1.0 | 1246 → 137 |
| Vent_Slats | 8 → 9 | 3 → 3 | 10.41 → 0.0 | 1.38 → 1.0 | 387 → 137 |
| Foot_FL | 8 → 9 | 3 → 3 | 30.0 → 0.0 | 1.19 → 1.0 | 1676 → 137 |
| Foot_FR | 8 → 9 | 3 → 3 | 30.0 → 0.0 | 1.19 → 1.0 | 1676 → 137 |
| Foot_BL | 8 → 9 | 3 → 3 | 30.0 → 0.0 | 1.19 → 1.0 | 1676 → 137 |
| Foot_BR | 8 → 9 | 3 → 3 | 30.0 → 0.0 | 1.19 → 1.0 | 1676 → 137 |

Angka awal → akhir. *Distorsi sudut* = rata-rata selisih sudut sudut-sudut face di 3D dan di UV;
*face terburuk* = rasio terbesar antara porsi luas UV dan porsi luas 3D sebuah face (1 = sempurna).

## Texel density dan packing

- Satu atlas 2048 × 2048 untuk semua part. *Average Islands Scale* hanya
  menyamakan island di dalam tiap object, jadi density tiap object diukur lalu diskalakan ke density
  body: semua part **137 px/m**.
- Island hero (panel depan, belakang, dan panel kaca tutup) diperbesar ×1.5 menjadi
  **206 px/m** (Challenge *Hero texel density*). Karena itu rata-rata body di tabel
  lebih tinggi dari part lain.
- Margin Pack Islands 25 px; celah terkecil yang terukur antar island 50 px.
  Bake margin 8 px, sengaja kurang dari setengah celah.
- **Overlap tak sengaja: 0 px** — diukur dengan merasterisasi setiap island base mesh.
- Overlap disengaja (Challenge *Intentional UV overlap*): Side_Panel: Solidify memberi sisi belakang UV yang sama, Mirror menaruh salinan di sisi +X; Vent_Slats: Array 6x dan Mirror depan-belakang memakai satu island yang sama (12 slat).
<!-- STATS:END -->

## Texture maps dan color space

| File | Input Principled BSDF | Color space | Alasan |
| --- | --- | --- | --- |
| `textures/crate_basecolor.png` | Base Color | sRGB | warna yang dilihat mata, disimpan dengan gamma sRGB |
| `textures/crate_roughness.png` | Roughness | Non-Color | angka 0–1; gamma sRGB akan menggeser nilainya |
| `textures/crate_metallic.png` | Metallic | Non-Color | angka 0/1, logam atau bukan |
| `textures/crate_normal.png` | Normal (lewat **Normal Map** node, tangent space) | Non-Color | arah XYZ yang dikodekan sebagai RGB |
| `textures/crate_emission.png` | Emission Color, Strength 6 | sRGB | warna cahaya; kekuatannya dari Emission Strength |

Node graph tersusun dari kiri ke kanan: lima Image Texture dalam dua frame
(**Color — sRGB** dan **Data — Non-Color**), Normal Map node, Principled BSDF, Material Output.
Material final tidak berisi node prosedural; sumber prosedural yang di-bake disimpan sebagai
`M_SciFiCrate_Procedural_Source` (fake user) sebagai catatan asal texture.

Texture dibuat dengan **bake** dari material prosedural (Cycles, mode EMIT per channel, NORMAL
tangent untuk normal map), dengan zona material dari atribut face `zone` (cat body, cat panel
samping, logam, kaca emissive, panel recessed).

## Bagian metal, non-metal, emission, dan normal detail

| Bagian | Di mana | Map yang menentukan |
| --- | --- | --- |
| Metal | handle, slat, kaki, tepi cat yang terkelupas (edge wear dari Bevel node) | Metallic 1, Roughness rendah + goresan memanjang |
| Non-metal | cat biru body, cat oranye panel samping, cat gelap panel recessed | Metallic 0, Roughness semi-gloss bervariasi + debu di celah (AO) |
| Emission | garis cyan tiap ±0.42 m dan bingkai pada panel kaca tutup | Emission map (hitam di tempat lain), Strength 6 |
| Normal detail | lubang perforasi panel recessed, rivet panel samping, butiran halus logam | Normal map dari Bump node, tanpa menambah geometry |

## Challenge (6)

| Challenge | Implementasi |
| --- | --- |
| Metal + painted surface | satu material berisi cat (Metallic 0) dan logam (Metallic 1); edge wear membuka logam di tepi cat |
| Custom emission mask | mask dibuat sendiri dari koordinat object: garis berulang + bingkai di panel kaca tutup |
| Custom roughness variation | noise besar pada cat, goresan memanjang pada logam, debu dari Ambient Occlusion menaikkan roughness di celah |
| Normal detail | perforasi, rivet, butiran logam di-bake ke normal map tangent space |
| Hero texel density | panel depan, panel belakang, dan panel kaca tutup diperbesar ×1.5 di UV |
| Intentional UV overlap | Mirror panel samping dan Array + Mirror 12 slat memakai island yang sama; hanya bentuk asli yang di-bake |

## Tugas tambahan: eksplorasi PBR material

| | |
| --- | --- |
| **Model** | Metal Toolbox |
| **Sumber** | Poly Haven — <https://polyhaven.com/a/metal_toolbox> |
| **Pembuat** | Mateusz Sadek |
| **Lisensi** | CC0 1.0 (public domain; bebas untuk pembelajaran, atribusi tetap dicantumkan) — lihat `extra/LICENSE.md` |
| **Isi** | 6 object, 14 228 polygon, glTF 1k |

| Texture map (`extra/textures/`) | Input | Color space |
| --- | --- | --- |
| `metal_toolbox_diff_1k.jpg` | Base Color | sRGB |
| `metal_toolbox_rough_1k.jpg` | Roughness | Non-Color |
| `metal_toolbox_metal_1k.jpg` | Metallic | Non-Color |
| `metal_toolbox_nor_gl_1k.jpg` | Normal (Normal Map node; konvensi OpenGL = Blender) | Non-Color |
| `metal_toolbox_ao_1k.jpg` | Occlusion lewat node group *glTF Material Output* | Non-Color |

Material bawaan file dihapus saat import, lalu Principled BSDF disusun manual. AO **tidak**
dikalikan ke Base Color karena Cycles sudah menghitung oklusi dari geometry (dikalikan berarti
gelap dua kali); AO diteruskan ke ekspor glTF agar viewer real-time di portal memakainya.
Perbandingan sebelum/sesudah: `screenshots/16_extra_before.png` dan `17_extra_after.png`; node
graph: `21_extra_node_graph.png`; map: `18_extra_maps.png`.

## Dokumentasi (screenshots/)

| Berkas | Isi yang diminta modul |
| --- | --- |
| `01_before_uv.png` | asset sebelum UV |
| `02_marked_seams.png`, `19_ui_seams_edit_mode.png` | marked seam (render dan Edit Mode Blender) |
| `03_initial_unwrap.png` | initial unwrap: body, panel samping, handle, slat, foot |
| `04_checker_initial.png`, `05_checker_fixed.png` | checker test sebelum dan sesudah perbaikan |
| `06_final_uv_layout.png`, `20_ui_uv_editor.png` | final UV layout (di atas Base Color, dan di UV Editor) |
| `07_node_graph.png` | Principled BSDF node graph |
| `08_basecolor.png`, `09_roughness.png`, `10_metallic.png` | Base Color / Roughness / Metallic |
| `11_normal.png` | Normal Map |
| `12_emission.png`, `13_emission_glow.png` | Emission (map dan dalam ruang gelap) |
| `14_final_material.png` | final material |
| `15_texture_maps.png` | kelima texture map berdampingan |
| `16`–`18`, `21` | tugas tambahan |

## Kendala dan solusi

- **Geometry body berbeda dari dugaan.** Aturan seam pertama mengira body hanya dibevel di 4 sudut
  tegak. Ternyata ke-12 tepi luarnya membulat 3 segment dengan patch di 8 sudut, sehingga aturan
  itu tidak mengenai edge apa pun dan 113 face menjadi satu island tertutup. Seam diganti: tiap face
  ikut sisi kotak yang paling searah dengan normalnya, seam di batas antar sisi.
- **Dinding rib panel samping tertarik miring.** Dinding rib awalnya menempel ke pelat, mengelilingi
  lubang tempat rib berdiri. Unwrap menutup lubang itu secara virtual (*Fill Holes*), sehingga tepi
  atas dinding ikut terkunci dan terdistorsi ±34°. Solusi: seam dipindah ke kaki dinding, jadi dinding
  menempel ke permukaan atas rib seperti tutup kotak — distorsi menjadi 0°.
- **Texel density berbeda antar part.** *Average Islands Scale* hanya menyamakan island di dalam tiap
  object; kaki masih ±30% lebih rendah dari slat. Solusi: density tiap object diukur dan UV-nya
  diskalakan ke density body.
- **Pack Islands tidak memindahkan semua part.** Unwrap tidak memilih UV, dan Pack Islands hanya
  memindahkan UV yang terpilih, sehingga island part lain tertinggal dan bertumpuk. Solusi: semua UV
  dipilih (A di UV Editor) sebelum pack, lalu overlap diukur per piksel.
- **Warna oranye bocor ke body.** Setiap object di-bake dengan margin-nya sendiri, dan margin panel
  samping melebar ke island body di sebelahnya. Solusi: bake margin dibuat kurang dari setengah celah
  pack.
- **Zona material tercampur di tepi bevel.** Atribut zona bertipe float dirata-rata oleh Bevel
  modifier (cat 0 + kaca 3 → 1.5, terbaca sebagai oranye). Solusi: atribut integer, yang disalin dari
  satu face.
- **Panel samping bertambal gelap.** Sisi belakang Solidify dan salinan Mirror memakai UV yang sama
  dan ikut di-bake dengan AO berbeda. Solusi: modifier yang menyalin UV dimatikan selama bake.

## Checklist video demo

Video direkam terpisah. Urutan yang disarankan, sesuai keterangan pengumpulan:

1. Seam di Edit Mode (Edge Select, seam merah)
2. Unwrap awal dan checker test yang memperlihatkan stretching
3. Seam tambahan, Average Islands Scale, island hero, Pack Islands
4. UV layout final di UV Editor
5. Node graph Principled BSDF dan color space tiap Image Texture
6. Tiap texture map (bisa lewat mode tampilan di portal)
7. Emission dalam ruang gelap
8. Hasil akhir di Rendered View
9. Challenge, lalu tugas tambahan sebelum/sesudah
