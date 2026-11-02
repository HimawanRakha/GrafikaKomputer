"use client";

// StageViewer — the React wrapper around the Three.js viewer in webgl/viewer.js.
//
// Division of work:
// - viewer.js (plain JS, no React) owns the canvas: it loads the GLB of each
//   stage, renders 60 times per second, and handles camera and keyboard.
// - This component owns the HTML around it: the HUD overlay and the control
//   panel (ViewerControls).
//
// Data flows both ways:
//   React → viewer: buttons call viewer.actions through actionsRef.
//   viewer → React: the viewer calls onInfo 10x per second; setInfo stores the
//                   snapshot and React re-renders the HUD and buttons from it.
//
// "use client" is required: this component uses hooks and the browser-only
// canvas/WebGL APIs, so it cannot render on the server.

import { useEffect, useRef, useState } from "react";
import { asset } from "@/lib/asset";
import { createCrateViewer } from "./webgl/viewer.js";
import ViewerControls from "./ViewerControls";

/** Snapshot the viewer sends 10x per second (see frame() in webgl/viewer.js). */
export interface ViewerInfo {
  stage: number;
  loading: { state: "loading" | "loaded" | "error"; stage: number };
  wireframe: boolean;
  xray: boolean;
  camera: "Perspective" | "Orthographic";
  view: "front" | "right" | "top" | "persp" | "custom";
}

/** The functions the viewer exposes (setStage, setView, toggleWireframe, …), typed from viewer.js itself. */
export type ViewerActions = ReturnType<typeof createCrateViewer>["actions"];

export default function StageViewer() {
  // Direct handle to the <canvas> element; Three.js needs the real DOM node.
  const canvasRef = useRef<HTMLCanvasElement>(null);
  // Bridge for the HTML buttons: they call into the running viewer through this ref.
  // A ref, not state: the actions never change and must not trigger a re-render.
  const actionsRef = useRef<ViewerActions | null>(null);

  // False when the browser cannot create a WebGL context (shows a fallback message).
  const [supported, setSupported] = useState(true);
  // Latest viewer snapshot; null until the first onInfo call (~100 ms after mount).
  const [info, setInfo] = useState<ViewerInfo | null>(null);

  // Runs once after the canvas is in the DOM (empty dependency array).
  // Creates the viewer, wires resize and focus tracking, and returns a cleanup
  // that tears everything down when the page is left.
  useEffect(() => {
    const canvas = canvasRef.current;
    if (!canvas) return;

    // Shortcuts reach the viewer only while the canvas is hovered or focused.
    // Plain variables (not state): only the keyboard handler reads them, nothing renders from them.
    let pointerOverCanvas = false;
    let canvasFocused = false;
    const isInputActive = () => pointerOverCanvas || canvasFocused;

    let viewer: ReturnType<typeof createCrateViewer>;
    try {
      viewer = createCrateViewer(canvas, {
        // asset() prepends the deploy basePath, so GLB URLs also work on GitHub Pages.
        assetBase: asset("/praktikum-9"),
        // Viewer → React: store each snapshot; React re-renders the HUD from it.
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

    // React → viewer: from now on the buttons can call viewer.actions.
    actionsRef.current = viewer.actions;

    // Watch the canvas itself, not window "resize": the canvas also changes size
    // when the grid layout reflows, even if the window size stays the same.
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

    // Cleanup on unmount: without it the old viewer keeps rendering and its
    // keyboard listener stays on window, so shortcuts would fire twice after
    // navigating away and back. dispose() also frees GPU geometry/materials.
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

  // Fallback when WebGL is unavailable: the screenshots in InfoSection still work.
  if (!supported) {
    return (
      <div className="rounded-2xl border border-red-900/60 bg-red-950/30 p-10 text-center text-sm text-red-200">
        Browser ini tidak dapat membuat WebGL context, jadi model 3D tidak bisa ditampilkan. Screenshot
        tiap tahap tetap tersedia di bawah.
      </div>
    );
  }

  // Layout: canvas on the left, control panel on the right (stacked on narrow screens).
  return (
    <div className="grid gap-6 lg:grid-cols-[1fr_320px]">
      <div className="rounded-2xl border border-slate-800 bg-slate-900/40 p-4">
        <div className="relative">
          {/* tabIndex makes the canvas focusable, so keyboard shortcuts can target it. */}
          <canvas
            ref={canvasRef}
            tabIndex={0}
            aria-label="Viewer 3D Sci-Fi Crate per tahap workflow Blender. Drag untuk orbit, scroll untuk zoom. Fokuskan canvas untuk memakai 1–5, Numpad 1/3/7/5/0/titik, W, dan X."
            className="block aspect-[16/10] w-full touch-none rounded-xl border border-slate-700 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-indigo-500"
          />
          {/* HUD overlay, rendered from the latest snapshot. pointer-events-none lets
              drags pass through to the canvas underneath. "-" until the first snapshot. */}
          <div className="pointer-events-none absolute left-2 top-2 rounded-lg border border-sky-400/30 bg-slate-950/70 px-2.5 py-1.5 text-[11px] leading-snug text-slate-200">
            <p className="mb-1 font-semibold text-white">P09_SciFi_Crate.blend</p>
            <p>
              Tahap: <span className="text-sky-300">{info ? info.stage : "-"}</span> / 5
            </p>
            <p>
              View:{" "}
              <span className="text-slate-100">
                {info ? `${info.camera} · ${info.view === "custom" ? "bebas" : info.view}` : "-"}
              </span>
            </p>
            <p>
              Model:{" "}
              <span className="text-slate-100">
                {!info
                  ? "-"
                  : info.loading.state === "loaded"
                    ? "loaded"
                    : info.loading.state === "error"
                      ? "gagal dimuat"
                      : "memuat…"}
              </span>
            </p>
          </div>
        </div>
        <p className="mt-3 text-center text-xs text-slate-500">
          Drag kiri: orbit &middot; drag kanan: pan &middot; scroll: zoom. Model diekspor dari Blender
          (modifier sudah di-apply saat ekspor, file .blend tetap non-destructive).
        </p>
      </div>

      {/* The panel gets the snapshot to read and the ref to call actions through. */}
      <ViewerControls info={info} actions={actionsRef} />
    </div>
  );
}
