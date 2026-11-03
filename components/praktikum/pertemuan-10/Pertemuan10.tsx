import InfoSection from "./InfoSection";
import PbrViewer from "./PbrViewer";

/**
 * Page for Pertemuan 10, registered as "pertemuan-10" in ../registry.tsx.
 *
 * Two independent halves, like Pertemuan 9:
 * - PbrViewer: the interactive 3D viewer (canvas + HUD + control panel).
 * - InfoSection: documentation of the UV and material work, read from stats.json.
 */
export default function Pertemuan10() {
  return (
    <div className="space-y-8">
      <PbrViewer />
      <InfoSection />
    </div>
  );
}
