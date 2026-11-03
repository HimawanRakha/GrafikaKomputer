"use client";

// ViewerControls — the side panel next to the canvas.
//
// It holds no state of its own: it reads the latest viewer snapshot (`info`) to
// know which button is active, reads stats.json for the UV numbers, and acts
// only by calling `actions.current?.…`. The viewer reports the change in its
// next snapshot and the panel re-renders from that.

import type { RefObject } from "react";
import { ControlCard, btnClass, segClass } from "@/components/ui/controls";
// Imported at build time; written by blender/build_pbr_crate.py in the same run as the GLB.
import stats from "@/public/praktikum-10/stats.json";
import type { ModeKey, ModelKey, ViewerActions, ViewerInfo } from "./PbrViewer";

export interface ViewerControlsProps {
  /** Null until the viewer sends its first snapshot (~100 ms after mount). */
  info: ViewerInfo | null;
  actions: RefObject<ViewerActions | null>;
}

const MODEL_BUTTONS: [ModelKey, string][] = [
  ["crate", "Sci-Fi Crate"],
  ["extra", "Metal Toolbox"],
];

/** [mode, button label, what the view shows and how to read it]. Order = keys 1–8. */
const MODE_BUTTONS: [ModeKey, string, string][] = [
  ["final", "Final", "Semua map terhubung ke material: Base Color, Roughness, Metallic, Normal, dan Emission."],
  ["plain", "Tanpa map", "Material abu-abu polos tanpa texture — tampilan sebelum material PBR diterapkan."],
  ["checker", "Checker", "Grid bernomor di atas UV. Kotak sama besar berarti texel density seragam; huruf tegak berarti orientasi island benar."],
  ["basecolor", "Base", "Base Color tanpa cahaya. Color space sRGB, karena isinya warna yang dilihat mata."],
  ["roughness", "Rough", "Channel G dari texture metallicRoughness glTF. Gelap = mengkilap, terang = kasar. Non-Color."],
  ["metallic", "Metal", "Channel B dari texture yang sama. Putih = logam, hitam = cat/kaca. Non-Color."],
  ["normal", "Normal", "Arah detail permukaan dalam tangent space; biru-ungu rata berarti datar. Non-Color, lewat Normal Map node."],
  ["emission", "Emit", "Bagian yang memancarkan cahaya sendiri. Color space sRGB, strength 6 sebagai aksen."],
];

/** One keyboard shortcut row in the legend. */
function KeyRow({ keys, action }: { keys: string; action: string }) {
  return (
    <div className="flex items-baseline justify-between gap-3 py-0.5">
      <kbd className="rounded border border-slate-700 bg-slate-800 px-1.5 py-0.5 font-mono text-[11px] text-slate-200">
        {keys}
      </kbd>
      <span className="text-right text-xs text-slate-400">{action}</span>
    </div>
  );
}

export default function ViewerControls({ info, actions }: ViewerControlsProps) {
  const model = info?.model ?? "crate";
  const mode = info?.mode ?? "final";
  const description = MODE_BUTTONS.find(([key]) => key === mode)?.[2] ?? "";
  // The toolbox has no emission map: say so instead of showing a black model without comment.
  const note = model === "extra" && mode === "emission" ? "Metal Toolbox tidak punya emission map, jadi tampil hitam." : null;

  return (
    <div className="flex flex-col gap-4">
      <ControlCard title="Model">
        <div className="grid grid-cols-2 gap-1">
          {MODEL_BUTTONS.map(([key, label]) => (
            <button
              key={key}
              type="button"
              aria-pressed={model === key}
              onClick={() => actions.current?.setModel(key)}
              className={segClass(model === key)}
            >
              {label}
            </button>
          ))}
        </div>
      </ControlCard>

      {/* Display modes: each one swaps the material to show one texture (or the checker). */}
      <ControlCard title="Tampilan (1–8)">
        <div className="grid grid-cols-4 gap-1">
          {MODE_BUTTONS.map(([key, label], index) => (
            <button
              key={key}
              type="button"
              title={`${index + 1}`}
              aria-pressed={mode === key}
              onClick={() => actions.current?.setMode(key)}
              className={segClass(mode === key)}
            >
              {label}
            </button>
          ))}
        </div>
        <p className="mt-3 text-xs leading-relaxed text-slate-400">{description}</p>
        {note ? <p className="mt-1 text-xs text-amber-300">{note}</p> : null}
        <div className="mt-3 grid grid-cols-2 gap-2">
          <button
            type="button"
            aria-pressed={info?.emission ?? true}
            onClick={() => actions.current?.toggleEmission()}
            className={segClass(info?.emission ?? true)}
          >
            Emission (E)
          </button>
          <button type="button" onClick={() => actions.current?.reset()} className={btnClass}>
            Reset
          </button>
        </div>
      </ControlCard>

      {/* UV numbers measured by the Blender script on the crate's base meshes. */}
      <ControlCard title="UV atlas crate">
        <dl className="space-y-1 text-xs">
          <div className="flex justify-between gap-3">
            <dt className="text-slate-400">Ukuran texture</dt>
            <dd className="font-mono text-slate-200">
              {stats.texSize} × {stats.texSize}
            </dd>
          </div>
          <div className="flex justify-between gap-3">
            <dt className="text-slate-400">Texel density</dt>
            <dd className="font-mono text-slate-200">{stats.texelBase} px/m</dd>
          </div>
          <div className="flex justify-between gap-3">
            <dt className="text-slate-400">Island hero (×{stats.hero})</dt>
            <dd className="font-mono text-slate-200">{stats.texelHeroIslands} px/m</dd>
          </div>
          <div className="flex justify-between gap-3">
            <dt className="text-slate-400">Overlap tak sengaja</dt>
            <dd className="font-mono text-emerald-300">{stats.overlapPixels} px</dd>
          </div>
          <div className="flex justify-between gap-3">
            <dt className="text-slate-400">Celah terkecil antar island</dt>
            <dd className="font-mono text-slate-200">{stats.minGapPx} px</dd>
          </div>
        </dl>
        <p className="mt-2 text-xs leading-relaxed text-slate-500">
          Semua part memakai density yang sama; hanya panel depan, belakang, dan panel kaca tutup yang
          diperbesar.
        </p>
      </ControlCard>

      <ControlCard title="Kontrol">
        <KeyRow keys="Drag kiri / kanan" action="Orbit / pan" />
        <KeyRow keys="Scroll" action="Zoom" />
        <KeyRow keys="1 – 8" action="Mode tampilan" />
        <KeyRow keys="E" action="Emission on / off" />
        <KeyRow keys="M" action="Ganti model" />
      </ControlCard>
    </div>
  );
}
