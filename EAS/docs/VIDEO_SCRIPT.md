# Naskah Video Progress Pekan 13 (± 4 menit 30 detik)

Rekam di resolusi 1920×1080, Game View *Free Aspect* atau 16:9, HUD petunjuk (H) dinyalakan di
segmen interaksi dan dimatikan di segmen visual. Tambahkan teks keterangan di editor video untuk
setiap judul segmen.

| Waktu | Segmen | Yang ditampilkan | Narasi / teks |
| --- | --- | --- | --- |
| 0:00 – 0:15 | 1. Identitas | Kartu judul: nama, NRP, pembagian kerja | "Kelompok 1 — Outpost-13 Workshop. Himawan: model Blender, texture, material. Frenaldy: script interaksi, lighting, post-processing." *(sesuaikan pembagian)* |
| 0:15 – 0:35 | 2. Konsep | Shot kamera **1. Wide** lalu **2. Facade** (tombol C) | Tema bengkel sci-fi di pos terdepan, jalur eksplorasi dari gerbang ke dalam workshop. |
| 0:35 – 0:55 | 3. Kemajuan | Screenshot kondisi awal (scene kosong / hanya model P9-P10) → scene sekarang; render `docs/img/props_lineup.png` | Yang ditambahkan selama sepekan: 13 prop Blender, texture PBR, 2 scene lighting, post-processing, 5 interaksi. |
| 0:55 – 1:30 | 4. Aset & material | Project window `Assets/EAS/Models` + Inspector import (Scale 1, Generate Lightmap UVs); Inspector `M_Wood`, `M_Stone`, `M_MetalPlate`, `M_MetalToolbox`, `M_Emission_Screen` | Asal aset (buatan kelompok vs Poly Haven CC0), cek scale/pivot/UV, Base Color–Metallic–Smoothness–Normal tiap material, paket metallic-smoothness, emission + light pendamping. |
| 1:30 – 2:15 | 5. Lighting | Shot **3. Interior** di Day lalu tekan N → Night pada posisi sama; pilih Sun dan Spot lampu jalan di Hierarchy (Inspector: tipe, warna, intensity, range, spot angle, shadow); bandingkan sebelum/sesudah bake (Lighting window → Baked Lightmaps) | Dua suasana, main light vs lokal, shadow soft, mode Realtime/Mixed/Baked, hasil bake: indirect + cahaya cyan terminal muncul setelah bake. |
| 2:15 – 2:45 | 6. Post-processing | Shot **2. Facade** (Night): tekan P (ON/OFF) dua kali; shot **3. Interior**: tekan O (AO ON/OFF); shot **4. Close-up DoF** | Tonemapping, color adjustments, bloom, AO pada kontak rak/barel, DoF pada close-up. Bloom dijaga agar tulisan tetap terbaca. |
| 2:45 – 3:35 | 7. Interaksi | Kembali ke player (C). Jalan dari spawn (WASD + mouse), tabrak pagar/dinding (collision), lompat, buka pintu (E), nyalakan/matikan lampu (E di saklar), ganti warna hover pod (E), lihat info terminal & toolbox (E), panel Day/Night | Kontrol keyboard + mouse, collider, dan feedback setiap interaksi. |
| 3:35 – 4:15 | 8. Eksperimen Inspector | Tekan 1/2/3/4 (atau ubah di Inspector) dari posisi kamera yang sama; tampilkan panel nilai di HUD | Kecepatan 3 vs 6, Smoothness 0.2 vs 0.8, intensity spot 4 vs 16, Bloom 0.2 vs 1.5 — nilai akhir 4 / 0.8 / 8–10 / 0.35–0.9 dan alasannya. |
| 4:15 – 4:30 | 9. Rencana | Teks daftar rencana | Day/Night tanpa load scene, interaksi tambahan, audio, optimasi; kendala emission vs light dan lightmap. |

## Checklist sebelum merekam

- [ ] `EAS → 1. Build Everything` sudah dijalankan tanpa error di Console.
- [ ] `EAS → 3. Bake Lighting Day & Night` selesai (catat durasi bake dan jumlah lightmap).
- [ ] Simpan satu screenshot sebelum bake dan satu sesudah bake dari shot yang sama.
- [ ] Untuk ON/OFF dan eksperimen, kamera tidak bergerak (pakai shot C atau berdiri diam).
- [ ] Setelah eksperimen, nilai akhir dimasukkan kembali di Edit Mode.
