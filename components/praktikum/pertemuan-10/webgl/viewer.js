// PBR viewer for Pertemuan 10: shows the UV-mapped crate (public/praktikum-10/crate.glb)
// and the Poly Haven toolbox (extra.glb), exported from the Blender scripts.
// Kept free of React, like Pertemuan 6, 7 and 9, and free of `window` at module
// top level because the portal imports it on the server while prerendering.
//
// Every display mode reads the textures that are inside the GLB itself, so what
// is shown is exactly what was exported: glTF packs Roughness into the G channel
// and Metallic into the B channel of one "metallicRoughness" texture.

import * as THREE from "three";
import { GLTFLoader } from "three/addons/loaders/GLTFLoader.js";
import { OrbitControls } from "three/addons/controls/OrbitControls.js";
import { RoomEnvironment } from "three/addons/environments/RoomEnvironment.js";

const MAX_PIXEL_RATIO = 2;

export const MODELS = {
  crate: { label: "Sci-Fi Crate", file: "crate.glb" },
  extra: { label: "Metal Toolbox", file: "extra.glb" },
};

/** Display modes: which texture (and which channel of it) is drawn. */
export const MODES = {
  final: { label: "Final" },
  plain: { label: "Tanpa map" },
  checker: { label: "Checker" },
  basecolor: { label: "Base Color" },
  roughness: { label: "Roughness" },
  metallic: { label: "Metallic" },
  normal: { label: "Normal" },
  emission: { label: "Emission" },
};
const MODE_KEYS = Object.keys(MODES);

// Draws one channel of a texture unlit. Data maps (roughness, metallic, normal)
// are decoded with sRGBTransferEOTF first so that, after the output conversion,
// the screen shows the stored numbers as plain grey levels, like the PNG file.
const CHANNEL_VERTEX = /* glsl */ `
  varying vec2 vUv;
  void main() {
    vUv = uv;
    gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
  }
`;
const CHANNEL_FRAGMENT = /* glsl */ `
  uniform sampler2D map;
  uniform int channel;   // 0 = RGB, 1 = G only, 2 = B only
  uniform bool isData;
  uniform bool hasMap;
  varying vec2 vUv;
  void main() {
    vec4 texel = hasMap ? texture2D(map, vUv) : vec4(0.0, 0.0, 0.0, 1.0);
    vec3 colour = channel == 1 ? vec3(texel.g) : channel == 2 ? vec3(texel.b) : texel.rgb;
    if (isData) colour = sRGBTransferEOTF(vec4(colour, 1.0)).rgb;
    gl_FragColor = vec4(colour, 1.0);
    #include <colorspace_fragment>
  }
`;

/** Numbered colour grid, like Blender's Color Grid: shows scale AND orientation of the UVs. */
function makeCheckerTexture() {
  const size = 1024;
  const cells = 8;
  const canvas = document.createElement("canvas");
  canvas.width = canvas.height = size;
  const ctx = canvas.getContext("2d");
  const step = size / cells;
  ctx.font = `bold ${step * 0.32}px sans-serif`;
  ctx.textAlign = "center";
  ctx.textBaseline = "middle";
  for (let row = 0; row < cells; row++) {
    for (let col = 0; col < cells; col++) {
      const hue = (col / cells) * 300;
      ctx.fillStyle = `hsl(${hue}, 55%, ${(row + col) % 2 ? 42 : 58}%)`;
      ctx.fillRect(col * step, row * step, step, step);
      ctx.fillStyle = "rgba(255,255,255,0.9)";
      ctx.fillText(`${"ABCDEFGH"[col]}${cells - row}`, col * step + step / 2, row * step + step / 2);
    }
  }
  const texture = new THREE.CanvasTexture(canvas);
  texture.colorSpace = THREE.SRGBColorSpace;
  texture.flipY = false; // glTF UV convention
  texture.anisotropy = 8;
  return texture;
}

/**
 * @param {HTMLCanvasElement} canvas
 * @param {{ assetBase?: string, onInfo?: (info: object) => void, isInputActive?: () => boolean }} options
 *   assetBase: URL prefix of public/praktikum-10 (includes the deploy basePath)
 */
export function createPbrViewer(
  canvas,
  { assetBase = "/praktikum-10", onInfo = () => {}, isInputActive = () => true } = {},
) {
  let disposed = false;

  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true });
  renderer.setPixelRatio(Math.min(window.devicePixelRatio, MAX_PIXEL_RATIO));
  renderer.outputColorSpace = THREE.SRGBColorSpace;
  renderer.toneMapping = THREE.AgXToneMapping; // same view transform as the Blender renders

  const scene = new THREE.Scene();
  scene.background = new THREE.Color("#0b1020");
  // Image-based lighting: metal reflects its surroundings, so it needs surroundings.
  const pmrem = new THREE.PMREMGenerator(renderer);
  const environment = pmrem.fromScene(new RoomEnvironment(), 0.04).texture;
  scene.environment = environment;
  const key = new THREE.DirectionalLight("#ffffff", 1.6);
  key.position.set(4, 8, 5);
  scene.add(key);

  const camera = new THREE.PerspectiveCamera(40, 1, 0.01, 200);
  const controls = new OrbitControls(camera, canvas);
  controls.enableDamping = true;

  // --- display materials ----------------------------------------------------
  const checkerTexture = makeCheckerTexture();
  const checkerMaterial = new THREE.MeshStandardMaterial({ map: checkerTexture, roughness: 0.7 });
  const plainMaterial = new THREE.MeshStandardMaterial({ color: "#bdbdbd", roughness: 0.5 });
  const channelMaterials = new Map(); // original material -> { mode -> ShaderMaterial }

  function channelMaterial(source, mode) {
    if (!channelMaterials.has(source)) channelMaterials.set(source, {});
    const cache = channelMaterials.get(source);
    if (!cache[mode]) {
      const pick = {
        basecolor: [source.map, 0, false],
        roughness: [source.roughnessMap, 1, true],
        metallic: [source.metalnessMap, 2, true],
        normal: [source.normalMap, 0, true],
        emission: [source.emissiveMap, 0, false],
      }[mode];
      cache[mode] = new THREE.ShaderMaterial({
        uniforms: {
          map: { value: pick[0] },
          channel: { value: pick[1] },
          isData: { value: pick[2] },
          hasMap: { value: Boolean(pick[0]) },
        },
        vertexShader: CHANNEL_VERTEX,
        fragmentShader: CHANNEL_FRAGMENT,
      });
    }
    return cache[mode];
  }

  // --- models ---------------------------------------------------------------
  const loader = new GLTFLoader();
  const models = new Map(); // key -> { root, meshes, centre, radius }
  let currentModel = "crate";
  let mode = "final";
  let emission = true;
  let loading = { state: "loading", model: currentModel };

  function prepare(gltf) {
    const root = gltf.scene;
    const meshes = [];
    root.traverse((object) => {
      if (object.isMesh) {
        object.userData.original = object.material;
        object.userData.emissiveIntensity = object.material.emissiveIntensity;
        meshes.push(object);
      }
    });
    const box = new THREE.Box3().setFromObject(root);
    const sphere = box.getBoundingSphere(new THREE.Sphere());
    return { root, meshes, centre: sphere.center, radius: sphere.radius };
  }

  /** Put the camera at a 3/4 view sized to the model (the two models differ ~10x in size). */
  function frame(entry) {
    controls.target.copy(entry.centre);
    const direction = new THREE.Vector3(0.95, 0.6, 1.25).normalize();
    camera.position.copy(entry.centre).addScaledVector(direction, entry.radius * 2.6);
    camera.near = entry.radius / 50;
    camera.far = entry.radius * 50;
    camera.updateProjectionMatrix();
    controls.minDistance = entry.radius * 1.2;
    controls.maxDistance = entry.radius * 6;
    controls.update();
  }

  function applyDisplay() {
    for (const [name, entry] of models) entry.root.visible = name === currentModel;
    const entry = models.get(currentModel);
    if (!entry) return;
    for (const mesh of entry.meshes) {
      const original = mesh.userData.original;
      original.emissiveIntensity = emission ? mesh.userData.emissiveIntensity : 0;
      mesh.material =
        mode === "final" ? original
        : mode === "plain" ? plainMaterial
        : mode === "checker" ? checkerMaterial
        : channelMaterial(original, mode);
    }
  }

  function setModel(name) {
    if (!MODELS[name]) return;
    currentModel = name;
    if (models.has(name)) {
      loading = { state: "loaded", model: name };
      applyDisplay();
      frame(models.get(name));
      return;
    }
    loading = { state: "loading", model: name };
    applyDisplay();
    loader.load(
      `${assetBase}/${MODELS[name].file}`,
      (gltf) => {
        if (disposed) {
          disposeObject(gltf.scene);
          return;
        }
        const entry = prepare(gltf);
        models.set(name, entry);
        scene.add(entry.root);
        if (currentModel === name) {
          loading = { state: "loaded", model: name };
          frame(entry);
        }
        applyDisplay();
      },
      undefined,
      (error) => {
        console.error(`[P10] gagal memuat ${MODELS[name].file}`, error);
        if (currentModel === name) loading = { state: "error", model: name };
      },
    );
  }

  function setMode(name) {
    if (!MODES[name]) return;
    mode = name;
    applyDisplay();
  }

  function toggleEmission() {
    emission = !emission;
    applyDisplay();
  }

  function reset() {
    mode = "final";
    emission = true;
    setModel("crate");
  }

  function disposeObject(root) {
    root.traverse((object) => {
      if (object.geometry) object.geometry.dispose();
      // The GLB's own material, even while a display mode has swapped it out.
      const material = object.userData.original ?? object.material;
      if (material?.dispose) {
        for (const texture of ["map", "roughnessMap", "metalnessMap", "normalMap", "emissiveMap", "aoMap"]) {
          material[texture]?.dispose();
        }
        material.dispose();
      }
    });
  }

  // --- keyboard: 1–8 display modes, E emission, M model ---------------------
  function onKeyDown(event) {
    if (!isInputActive() || event.ctrlKey || event.metaKey || event.altKey) return;
    let handled = true;
    if (/^[1-8]$/.test(event.key)) setMode(MODE_KEYS[Number(event.key) - 1]);
    else if (event.key === "e" || event.key === "E") toggleEmission();
    else if (event.key === "m" || event.key === "M") setModel(currentModel === "crate" ? "extra" : "crate");
    else handled = false;
    if (handled) event.preventDefault();
  }
  window.addEventListener("keydown", onKeyDown);

  function resize(width, height) {
    if (!width || !height) return;
    renderer.setSize(width, height, false);
    camera.aspect = width / height;
    camera.updateProjectionMatrix();
  }

  // --- loop -----------------------------------------------------------------
  let infoTimer = 0;
  let last = performance.now();
  function loop(now) {
    if (disposed) return;
    infoTimer += Math.min((now - last) / 1000, 0.05);
    last = now;
    controls.update();
    renderer.render(scene, camera);
    // React only needs a snapshot now and then, not every frame.
    if (infoTimer >= 0.1) {
      infoTimer = 0;
      onInfo({ model: currentModel, mode, emission, loading });
    }
    requestAnimationFrame(loop);
  }

  setModel(currentModel);
  requestAnimationFrame(loop);

  const actions = { setModel, setMode, toggleEmission, reset };

  function dispose() {
    disposed = true;
    window.removeEventListener("keydown", onKeyDown);
    controls.dispose();
    for (const { root } of models.values()) disposeObject(root);
    for (const cache of channelMaterials.values()) for (const material of Object.values(cache)) material.dispose();
    checkerTexture.dispose();
    checkerMaterial.dispose();
    plainMaterial.dispose();
    environment.dispose();
    pmrem.dispose();
    renderer.dispose();
  }

  return { resize, actions, dispose };
}
