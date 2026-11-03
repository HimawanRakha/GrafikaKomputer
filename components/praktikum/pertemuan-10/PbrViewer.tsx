"use client";

// PbrViewer — the React wrapper around the Three.js viewer in webgl/viewer.js.
//
// Same split as Pertemuan 9:
// - viewer.js (plain JS, no React) owns the canvas: it loads crate.glb / extra.glb,
//   swaps display materials (final, checker, one map at a time) and renders.
// - This component owns the HTML around it: the HUD overlay and the control panel.
//
// Data flows both ways:
//   React → viewer: buttons call viewer.actions through actionsRef.
//   viewer → React: the viewer calls onInfo 10x per second; setInfo stores the
//                   snapshot and React re-renders the HUD and buttons from it.

import { useEffect, useRef, useState } from "react";
import { asset } from "@/lib/asset";
import { MODELS, MODES, createPbrViewer } from "./webgl/viewer.js";
import ViewerControls from "./ViewerControls";

export type ModelKey = keyof typeof MODELS;
export type ModeKey = keyof typeof MODES;

/** Snapshot the viewer sends 10x per second (see loop() in webgl/viewer.js). */
export interface ViewerInfo {
  model: ModelKey;
  mode: ModeKey;
  emission: boolean;
  loading: { state: "loading" | "loaded" | "error"; model: ModelKey };
}

/** The functions the viewer exposes (setModel, setMode, toggleEmission, reset), typed from viewer.js. */
export type ViewerActions = ReturnType<typeof createPbrViewer>["actions"];

export default function PbrViewer() {
  // Direct handle to the <canvas> element; Three.js needs the real DOM node.
  const canvasRef = useRef<HTMLCanvasElement>(null);
  // Bridge for the HTML buttons. A ref, not state: the actions never change.
  const actionsRef = useRef<ViewerActions | null>(null);

  // False when the browser cannot create a WebGL context (shows a fallback message).
  const [supported, setSupported] = useState(true);
  // Latest viewer snapshot; null until the first onInfo call (~100 ms after mount).
  const [info, setInfo] = useState<ViewerInfo | null>(null);

  // Runs once after the canvas is in the DOM; the returned cleanup tears it all down.
  useEffect(() => {
    const canvas = canvasRef.current;
    if (!canvas) return;

    // Shortcuts reach the viewer only while the canvas is hovered or focused.
    let pointerOverCanvas = false;
    let canvasFocused = false;
    const isInputActive = () => pointerOverCanvas || canvasFocused;

    let viewer: ReturnType<typeof createPbrViewer>;
    try {
      viewer = createPbrViewer(canvas, {
        // asset() prepends the deploy basePath, so the GLB URLs also work on GitHub Pages.
        assetBase: asset("/praktikum-10"),
        onInfo: (next: object) => setInfo(next as ViewerInfo),
        isInputActive,
      });
    } catch (error) {
      // THREE.WebGLRenderer throws when the browser cannot create a WebGL context.
      console.error("[Three.js] WebGL tidak tersedia di browser ini", error);
      // One-off failure path that runs at most once, not a render cascade.
      // eslint-disable-next-line react-hooks/set-state-in-effect
      setSupported(false);
      return;
    }

    actionsRef.current = viewer.actions;

    // Watch the canvas itself: it also resizes when the grid layout reflows.
    const observer = new ResizeObserver(([entry]) => {
      viewer.resize(entry.contentRect.width, entry.contentRect.height);
    });
    observer.observe(canvas);

    const onMouseEnter = () => (pointerOverCanvas = true);
    const onMouseLeave = () => (pointerOverCanvas = false);
    const onFocus = () => (canvasFocused = true);
    const onBlur = () => (canvasFocused = false);
    canvas.addEventListener("mouseenter", onMouseEnter);
    canvas.addEventListener("mouseleave", onMouseLeave);
    canvas.addEventListener("focus", onFocus);
    canvas.addEventListener("blur", onBlur);

    // Cleanup on unmount: stops the render loop, removes the window keyboard
    // listener and frees GPU memory, so navigating back does not double anything.
    return () => {
      observer.disconnect();
      canvas.removeEventListener("mouseenter", onMouseEnter);
      canvas.removeEventListener("mouseleave", onMouseLeave);
      canvas.removeEventListener("focus", onFocus);
      canvas.removeEventListener("blur", onBlur);
      viewer.dispose();
      actionsRef.current = null;
    };
  }, []);

  if (!supported) {
    return (
      <div className="rounded-2xl border border-red-900/60 bg-red-950/30 p-10 text-center text-sm text-red-200">
        Browser ini tidak dapat membuat WebGL context, jadi model 3D tidak bisa ditampilkan. Screenshot
        proses tetap tersedia di bawah.
      </div>
    );
  }

  const loadingText = !info
    ? "-"
    : info.loading.state === "loaded"
      ? "loaded"
      : info.loading.state === "error"
        ? "gagal dimuat"
        : "memuat…";

  // Layout: canvas on the left, control panel on the right (stacked on narrow screens).
  return (
    <div className="grid gap-6 lg:grid-cols-[1fr_320px]">
      <div className="rounded-2xl border border-slate-800 bg-slate-900/40 p-4">
        <div className="relative">
          {/* tabIndex makes the canvas focusable, so keyboard shortcuts can target it. */}
          <canvas
            ref={canvasRef}
            tabIndex={0}
            aria-label="Viewer 3D material PBR. Drag untuk orbit, scroll untuk zoom. Fokuskan canvas untuk memakai 1–8, E, dan M."
            className="block aspect-[16/10] w-full touch-none rounded-xl border border-slate-700 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-indigo-500"
          />
          {/* HUD overlay from the latest snapshot; pointer-events-none lets drags reach the canvas. */}
          <div className="pointer-events-none absolute left-2 top-2 rounded-lg border border-sky-400/30 bg-slate-950/70 px-2.5 py-1.5 text-[11px] leading-snug text-slate-200">
            <p className="mb-1 font-semibold text-white">{info ? MODELS[info.model].label : "-"}</p>
            <p>
              Tampilan: <span className="text-sky-300">{info ? MODES[info.mode].label : "-"}</span>
            </p>
            <p>
              Emission: <span className="text-slate-100">{info ? (info.emission ? "on" : "off") : "-"}</span>
            </p>
            <p>
              Model: <span className="text-slate-100">{loadingText}</span>
            </p>
          </div>
        </div>
        <p className="mt-3 text-center text-xs text-slate-500">
          Drag kiri: orbit &middot; drag kanan: pan &middot; scroll: zoom. Model dan texture diekspor dari
          Blender; mode per-map membaca texture yang ada di dalam GLB.
        </p>
      </div>

      {/* The panel gets the snapshot to read and the ref to call actions through. */}
      <ViewerControls info={info} actions={actionsRef} />
    </div>
  );
}
