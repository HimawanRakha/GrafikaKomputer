import InfoSection from "./InfoSection";
import StageViewer from "./StageViewer";

/**
 * Page for Pertemuan 9, registered as "pertemuan-9" in ../registry.tsx.
 *
 * Two independent halves:
 * - StageViewer: the interactive 3D viewer (canvas + HUD + control panel).
 * - InfoSection: static documentation of the Blender work (workflow, screenshots,
 *   operations, modifiers, experiments, Q&A, checklist).
 * They share no state, so this component only lays them out vertically.
 */
export default function Pertemuan9() {
  return (
    <div className="space-y-8">
      <StageViewer />
      <InfoSection />
    </div>
  );
}
