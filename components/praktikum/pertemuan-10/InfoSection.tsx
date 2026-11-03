import Image from "next/image";
import Section from "@/components/ui/Section";
import { asset } from "@/lib/asset";
import stats from "@/public/praktikum-10/stats.json";

// InfoSection — the documentation half of the page (no interactivity, no state).
//
// Text lives in plain arrays below and the JSX only maps them to elements.
// Every number about the UVs (seams, islands, distortion, texel density, overlap)
// is read from stats.json, written by the Blender script that made the asset,
// so the page cannot drift from the .blend file.

/** [step, what was done]: the module's workflow, in order. */
const WORKFLOW: [string, string][] = [
  ["Persiapan model", "asset Praktikum 9 dibuka; scale semua part (1, 1, 1), Merge by Distance, Recalculate Normal"],
  ["Mark Seam", "seam awal hanya memisahkan permukaan yang menghadap atas/bawah dari yang tegak"],
  ["Unwrap", "Angle Based per object — tiap part mengisi kotak 0–1 sendiri"],
  ["Checker Test", "Color Grid bernomor memperlihatkan stretching dan texel density yang tidak seragam"],
  ["UV Island Adjustment", "seam tambahan, unwrap ulang semua part bersama, Average Islands Scale"],
  ["Texel Density", "density tiap object diukur dan disamakan; island hero (panel depan, belakang, layar tutup) ×1.5"],
  ["Pack Islands", "satu atlas, rotasi kelipatan 90° (tepi island tetap lurus), margin aman, overlap diperiksa per piksel"],
  ["Bake texture", "material prosedural di-bake ke lima image map"],
  ["Principled BSDF", "Image Texture → Base Color, Roughness, Metallic, Normal Map, Emission dengan color space yang benar"],
  ["Final check", "Material Preview / Rendered, path texture relatif, file dibuka ulang dari folder lain tanpa texture hilang"],
];

/** [file in public/praktikum-10/screenshots, caption, width, height]. */
const SCREENSHOTS: [string, string, number, number][] = [
  ["01_before_uv", "1. Asset sebelum UV (Praktikum 9)", 1280, 800],
  ["02_marked_seams", "2. Marked seam awal (merah)", 1280, 800],
  ["19_ui_seams_edit_mode", "2b. Seam di Edit Mode Blender", 1380, 887],
  ["03_initial_unwrap", "3. Initial unwrap: body, panel, handle, slat, foot — masing-masing 0–1", 2704, 560],
  ["04_checker_initial", "4. Checker test awal: stretching dan density tidak seragam", 1280, 800],
  ["05_checker_fixed", "5. Checker setelah perbaikan", 1280, 800],
  ["06_final_uv_layout", "6. Final UV layout di atas Base Color", 1024, 1024],
  ["20_ui_uv_editor", "6b. UV Editor Blender", 1380, 887],
  ["07_node_graph", "7. Node graph Principled BSDF", 1380, 887],
  ["08_basecolor", "8. Base Color", 1280, 800],
  ["09_roughness", "9. Roughness", 1280, 800],
  ["10_metallic", "10. Metallic", 1280, 800],
  ["11_normal", "11. Normal Map", 1280, 800],
  ["12_emission", "12. Emission", 1280, 800],
  ["13_emission_glow", "13. Emission dalam ruang gelap", 1280, 800],
  ["14_final_material", "14. Final material", 1280, 800],
  ["15_texture_maps", "15. Lima texture map: base, rough, metal, normal, emission", 2704, 560],
];

/** Why each map uses its colour space. Keyed by the Principled input in stats.maps. */
const MAP_REASON: Record<string, string> = {
  "Base Color": "berisi warna yang dilihat mata, jadi disimpan dengan gamma sRGB",
  Roughness: "berisi angka 0–1; gamma sRGB akan menggeser nilainya",
  Metallic: "berisi angka 0 atau 1 (logam / bukan logam)",
  Normal: "berisi arah XYZ yang dikodekan sebagai RGB; masuk lewat Normal Map node",
  "Emission Color": "berisi warna cahaya, jadi sRGB; kekuatan diatur Emission Strength",
  "Occlusion (glTF)": "berisi angka bayangan 0–1; hanya untuk ekspor glTF, Cycles menghitung AO sendiri",
};

const SURFACES: [string, string][] = [
  ["Metal", "Handle, slat ventilasi, keempat kaki, dan tepi body/panel yang catnya terkelupas (edge wear) — Metallic 1, Roughness rendah dengan goresan memanjang."],
  ["Non-metal", "Cat biru body, cat oranye panel samping, cat gelap panel recessed — Metallic 0, Roughness semi-gloss yang bervariasi oleh noise dan debu di celah."],
  ["Emission", "Garis-garis cyan dan bingkai pada panel kaca di tutup; area lain hitam di emission map, jadi hanya aksen yang menyala."],
  ["Normal detail", "Lubang perforasi pada panel recessed depan/belakang, rivet di tepi panel samping, dan butiran halus pada logam — semuanya dari normal map, bukan geometry."],
];

const CHALLENGES: [string, string][] = [
  ["Metal + painted surface", "satu material: cat (Metallic 0) dan logam (Metallic 1); edge wear dari Bevel node membuka logam di tepi cat"],
  ["Custom emission mask", "mask emission dibuat sendiri: garis tiap 0.42 m dan bingkai di panel kaca tutup"],
  ["Custom roughness variation", "noise skala besar untuk cat, goresan memanjang untuk logam, debu dari Ambient Occlusion menaikkan roughness di celah"],
  ["Normal detail", "perforasi, rivet, dan butiran logam di-bake dari Bump node ke normal map tangent space"],
  ["Hero texel density", "panel depan, belakang, dan layar tutup mendapat ×1.5 texel density karena paling sering dilihat"],
  ["Intentional UV overlap", "Mirror panel samping dan Array 12 slat memakai island yang sama; hanya bentuk asli yang di-bake"],
];

const PROBLEMS: [string, string][] = [
  [
    "Body tidak seperti dugaan awal",
    "Aturan seam pertama mengira body hanya dibevel di 4 sudut tegak. Ternyata ke-12 tepi luarnya membulat 3 segment dengan patch di 8 sudut, sehingga aturan itu tidak mengenai edge apa pun dan 113 face menjadi satu island tertutup. Seam diganti: tiap face ikut sisi kotak yang paling searah dengan normalnya, seam di batas antar sisi.",
  ],
  [
    "Dinding rib panel samping tertarik miring",
    "Dinding rib awalnya menempel ke pelat, mengelilingi lubang tempat rib berdiri. Unwrap menutup lubang itu secara virtual (Fill Holes), sehingga tepi atas dinding ikut terkunci dan terdistorsi ±34°. Solusi: seam dipindah ke kaki dinding, jadi dinding menempel ke permukaan atas rib seperti tutup kotak — distorsi menjadi 0°.",
  ],
  [
    "Texel density berbeda antar part",
    "Average Islands Scale hanya menyamakan island di dalam tiap object; kaki masih ±30% lebih rendah dari slat. Solusi: density tiap object diukur dan UV-nya diskalakan ke density body, sehingga semua part sama.",
  ],
  [
    "Pack Islands tidak memindahkan semua part",
    "Unwrap tidak memilih UV, dan Pack Islands hanya memindahkan UV yang terpilih, sehingga island part lain tertinggal dan bertumpuk. Solusi: semua UV dipilih (A di UV Editor) sebelum pack; overlap kemudian diukur per piksel = 0.",
  ],
  [
    "Warna oranye bocor ke body",
    "Tiap object di-bake dengan margin-nya sendiri; margin panel samping melebar ke island body di sebelahnya. Solusi: bake margin dibuat kurang dari setengah celah pack (8 px vs celah ±24 px).",
  ],
  [
    "Zona material tercampur di tepi bevel",
    "Atribut zona bertipe float dirata-rata oleh Bevel modifier (cat 0 + kaca 3 → 1.5, terbaca sebagai oranye). Solusi: atribut bertipe integer, yang disalin dari satu face, bukan dirata-rata.",
  ],
  [
    "Panel samping bertambal gelap",
    "Sisi belakang Solidify dan salinan Mirror memakai UV yang sama dan ikut di-bake, masing-masing dengan AO berbeda. Solusi: modifier yang menyalin UV dimatikan selama bake, jadi hanya bentuk asli yang menulis texture.",
  ],
];

const TEAM: [string, string, string][] = [
  ["Frenaldy Bestabba Hasugian", "5025241156", "Halaman portal React pertemuan 10: viewer Three.js PBR (mode per-map, checker, emission, dua model), panel kontrol, dan dokumentasi di portal"],
  ["Himawan Rakha Bhadra", "5025241028", "Workflow Blender: seam, unwrap, checker test, texel density dan packing, material PBR dan bake texture, tugas tambahan Poly Haven, screenshot"],
];

const CHECKLIST = [
  "P10_Kelompok1_SciFiCrate.blend, folder textures/, screenshots/, dan README.md tersedia",
  "Seam dibuat manual dan fungsi tiap UV island dijelaskan",
  "Checker test sebelum dan sesudah perbaikan didokumentasikan",
  `Texel density diperiksa, margin pack ${stats.marginPx} px, overlap tak sengaja ${stats.overlapPixels} px`,
  "Principled BSDF memakai Base Color, Roughness, Metallic, Normal Map, dan Emission",
  "Base Color dan Emission sRGB; Roughness, Metallic, Normal Non-Color",
  "Normal Map lewat Normal Map node, emission sebagai aksen, node graph tersusun dalam frame",
  "Path texture relatif (//textures/…), file dibuka dari folder lain tanpa texture hilang",
  "Enam challenge dikerjakan (minimal dua)",
  "Tugas tambahan: model CC0 dengan Base Color, Roughness, Metallic, Normal, dan AO",
  "Asset siap untuk Praktikum 11 (lighting, camera, rendering)",
];

/** A wide table with a heading row; every pertemuan page uses the same look. */
function Table({ head, rows }: { head: string[]; rows: (string | number)[][] }) {
  return (
    <div className="overflow-x-auto">
      <table className="w-full min-w-[560px] text-left text-sm">
        <thead>
          <tr className="border-b border-slate-800 text-xs uppercase tracking-wide text-slate-500">
            {head.map((cell) => (
              <th key={cell} className="py-2 pr-4 font-medium">
                {cell}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => (
            <tr key={String(row[0])} className="border-b border-slate-800/60 align-top last:border-0">
              {row.map((cell, index) => (
                <td key={index} className={`py-2 pr-4 ${index === 0 ? "text-slate-100" : "font-mono text-xs text-slate-300"}`}>
                  {cell}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

/** One documentation image; asset() adds the deploy basePath that next/image would not. */
function Shot({ file, caption, width, height }: { file: string; caption: string; width: number; height: number }) {
  return (
    <figure className="overflow-hidden rounded-xl border border-slate-800 bg-slate-950/40">
      <Image
        src={asset(`/praktikum-10/screenshots/${file}.webp`)}
        alt={caption}
        width={width}
        height={height}
        sizes="(min-width: 1024px) 33vw, (min-width: 640px) 50vw, 100vw"
        className="h-auto w-full"
      />
      <figcaption className="px-3 py-2 text-xs text-slate-300">{caption}</figcaption>
    </figure>
  );
}

/** "a → b" for a before/after pair. */
const arrow = (a: number | string, b: number | string) => `${a} → ${b}`;

/** Renders every documentation section from the data above, in the module's order. */
export default function InfoSection() {
  const parts = Object.entries(stats.parts);

  return (
    <div className="space-y-6">
      <Section title="Pembagian tugas" description="Kelompok 1.">
        <Table head={["Anggota", "NRP", "Bagian"]} rows={TEAM} />
      </Section>

      <Section title="Workflow UV & material" description="Urutan pengerjaan sesuai modul, dari geometry siap sampai material final.">
        <ol className="space-y-2">
          {WORKFLOW.map(([step, detail], index) => (
            <li key={step} className="flex gap-3 text-sm">
              <span className="mt-0.5 flex h-5 w-5 shrink-0 items-center justify-center rounded-full bg-indigo-500/20 text-[11px] font-semibold text-indigo-300">
                {index + 1}
              </span>
              <span>
                <span className="font-medium text-slate-100">{step}</span>
                <span className="text-slate-400"> — {detail}</span>
              </span>
            </li>
          ))}
        </ol>
      </Section>

      <Section title="Dokumentasi proses" description="Render Cycles dan screenshot UI Blender, dihasilkan oleh script yang sama.">
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {SCREENSHOTS.map(([file, caption, width, height]) => (
            <Shot key={file} file={file} caption={caption} width={width} height={height} />
          ))}
        </div>
      </Section>

      {/* Per-part numbers before and after the fix, straight from stats.json. */}
      <Section
        title="Seam, UV island, dan distorsi"
        description="Awal = seam pertama + unwrap per object. Akhir = seam tambahan, satu atlas, Average Islands Scale, hero, pack."
      >
        <Table
          head={["Part", "Seam", "Island", "Distorsi sudut (°)", `Texel density (px/m @ ${stats.texSize})`]}
          rows={parts.map(([name, part]) => [
            name,
            arrow(part.seams.initial, part.seams.final),
            arrow(part.initial.islands, part.final.islands),
            arrow(part.initial.angleError, part.final.angleError),
            arrow(part.initial.texelDensity, part.final.texelDensity),
          ])}
        />
        <ul className="mt-4 space-y-1.5 text-sm text-slate-400">
          <li>
            <span className="text-slate-200">Body</span> — island per sisi kotak (depan, belakang, kiri, kanan, atas, bawah);
            strip bevel dan patch sudut ikut sisi yang paling searah, dinding recess menjadi island kecil sendiri.
          </li>
          <li>
            <span className="text-slate-200">Panel samping</span> — pelat datar, dan permukaan atas rib bersama
            keempat dindingnya yang terlipat keluar seperti tutup kotak.
          </li>
          <li>
            <span className="text-slate-200">Handle</span> — sisi depan dan belakang huruf U (datar), strip luar dan dalam yang
            terbuka lurus, dua tutup bawah tiang.
          </li>
          <li>
            <span className="text-slate-200">Slat dan foot</span> — sabuk yang dipotong satu edge, ditambah dua tutup ujung.
          </li>
        </ul>
      </Section>

      <Section title="Texel density & packing" description="Diukur dari base mesh setelah pack.">
        <ul className="space-y-1.5 text-sm text-slate-300">
          <li>
            Satu atlas {stats.texSize} × {stats.texSize} untuk semua part. Average Islands Scale menyamakan island di dalam
            tiap object; lalu density tiap object diukur dan diskalakan ke density body, sehingga semua part{" "}
            {stats.texelBase} px/m. Island hero diperbesar ×{stats.hero} menjadi {stats.texelHeroIslands} px/m.
          </li>
          <li>
            Margin Pack Islands {stats.marginPx} px; celah terkecil yang terukur antar island {stats.minGapPx} px; bake margin{" "}
            {stats.bakeMarginPx} px (kurang dari setengah celah).
          </li>
          <li>Overlap tak sengaja pada base mesh: {stats.overlapPixels} px (dihitung dengan merasterisasi setiap island).</li>
          {stats.intentionalOverlap.map((line) => (
            <li key={line}>Overlap disengaja — {line}.</li>
          ))}
        </ul>
      </Section>

      <Section title="Texture map & color space" description="Image Texture → Principled BSDF; tidak ada node prosedural di material final.">
        <Table
          head={["File", "Input", "Color space", "Alasan"]}
          rows={stats.maps.map((map) => [map.file, map.input, map.colorSpace, MAP_REASON[map.input] ?? ""])}
        />
      </Section>

      <Section title="Metal, non-metal, emission, normal detail">
        <dl className="space-y-3">
          {SURFACES.map(([title, detail]) => (
            <div key={title}>
              <dt className="text-sm font-medium text-slate-100">{title}</dt>
              <dd className="mt-1 text-sm leading-relaxed text-slate-400">{detail}</dd>
            </div>
          ))}
        </dl>
      </Section>

      <Section title={`Challenge yang dikerjakan (${CHALLENGES.length})`} description="Modul meminta minimal dua.">
        <dl className="space-y-3">
          {CHALLENGES.map(([title, detail]) => (
            <div key={title}>
              <dt className="text-sm font-medium text-slate-100">{title}</dt>
              <dd className="mt-1 text-sm leading-relaxed text-slate-400">{detail}</dd>
            </div>
          ))}
        </dl>
      </Section>

      <Section title="Tugas tambahan: eksplorasi PBR material" description={`${stats.extra.name} oleh ${stats.extra.author}.`}>
        <Table
          head={["Sumber", "Lisensi", "Object", "Polygon"]}
          rows={[[stats.extra.source, stats.extra.license, stats.extra.objects, stats.extra.polygons]]}
        />
        <div className="mt-4">
          <Table
            head={["File", "Input", "Color space", "Alasan"]}
            rows={stats.extra.maps.map((map) => [map.file, map.input, map.colorSpace, MAP_REASON[map.input] ?? ""])}
          />
        </div>
        <div className="mt-4 grid gap-4 sm:grid-cols-2">
          <Shot file="16_extra_before" caption="Sebelum: material bawaan dihapus, abu-abu polos" width={1280} height={800} />
          <Shot file="17_extra_after" caption="Sesudah: map dihubungkan manual ke Principled BSDF" width={1280} height={800} />
          <Shot file="21_extra_node_graph" caption="Node graph Metal Toolbox" width={1380} height={887} />
          <Shot file="18_extra_maps" caption="Texture map: diffuse, rough, metal, normal, AO" width={2704} height={560} />
        </div>
      </Section>

      <Section title="Kendala dan solusi">
        <dl className="space-y-4">
          {PROBLEMS.map(([title, detail]) => (
            <div key={title}>
              <dt className="text-sm font-medium text-slate-100">{title}</dt>
              <dd className="mt-1 text-sm leading-relaxed text-slate-400">{detail}</dd>
            </div>
          ))}
        </dl>
      </Section>

      <Section title="Checklist pengumpulan">
        <ul className="grid gap-2 sm:grid-cols-2">
          {CHECKLIST.map((item) => (
            <li key={item} className="flex gap-2 text-sm text-slate-300">
              <span className="text-emerald-400">✓</span>
              <span>{item}</span>
            </li>
          ))}
        </ul>
      </Section>
    </div>
  );
}
