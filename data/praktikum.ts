export type PraktikumStatus = "available" | "coming-soon";

export interface PraktikumMeta {
  slug: string;
  pertemuan: number;
  judul: string;
  topik: string;
  deskripsi: string;
  tags: string[];
  status: PraktikumStatus;
}

// Tambahkan entri baru di sini setiap ada tugas praktikum berikutnya.
// Halaman /pertemuan/[slug] akan otomatis merender komponen yang didaftarkan
// di components/praktikum/registry.tsx sesuai slug di bawah ini.
export const praktikumList: PraktikumMeta[] = [
  {
    slug: "pertemuan-1",
    pertemuan: 1,
    judul: "Graphics Playground",
    topik: "Introduction to Computer Graphics",
    deskripsi: "Mini aplikasi grafika interaktif: menggambar primitive 2D (line, rectangle, circle, triangle, star) dengan warna pilihan sendiri, animasi berbasis frame, interaksi mouse dan keyboard, serta panel FPS — seluruhnya di atas HTML Canvas 2D.",
    tags: ["Canvas 2D", "Primitive & Koordinat", "Animasi", "Input Mouse & Keyboard", "FPS & Frame Time"],
    status: "available",
  },
  {
    slug: "pertemuan-2",
    pertemuan: 2,
    judul: "WebGL Primitive Playground",
    topik: "WebGL Fundamental",
    deskripsi: "Pipeline WebGL2 dari nol: vertex data disiapkan sebagai Float32Array, diunggah ke buffer GPU, dihubungkan ke attribute, lalu digambar lewat shader sendiri. Berisi triangle, rectangle, star, dan point grid dengan vertex color yang diinterpolasi, tiga object yang memantul di batas NDC dengan arah dan kecepatan berbeda, kontrol keyboard state-based, serta primitive baru yang muncul di posisi klik.",
    tags: ["WebGL2", "Buffer & Attribute", "Vertex & Fragment Shader", "NDC", "Vertex Color", "Draw Mode"],
    status: "available",
  },
  {
    slug: "pertemuan-3",
    pertemuan: 3,
    judul: "Interactive Transformation Playground",
    topik: "Transformation & Coordinate System",
    deskripsi: "Model Matrix di atas WebGL2: geometry tetap di local coordinate sementara translation, rotation, dan uniform/non-uniform scaling digabung lewat matrix multiplication dan dikirim sebagai uniform mat3. Dua object berbagi satu geometry triangle, satu object beranimasi otomatis, sebuah pintu berengsel mendemonstrasikan pivot, kontrol keyboard state-based dengan deltaTime, dua urutan transformasi yang bisa dibandingkan langsung, serta HUD posisi/rotasi/skala.",
    tags: ["WebGL2", "Transformation Matrix", "Local & World Space", "Matrix Composition", "Pivot", "Delta Time"],
    status: "available",
  },
  {
    slug: "pertemuan-4",
    pertemuan: 4,
    judul: "Rotating 3D Cube Camera Playground",
    topik: "Camera, Projection & 3D",
    deskripsi: "Rantai Model → View → Projection lengkap di atas WebGL2. Tiga cube 36 vertex dengan warna per sisi berbagi satu buffer GPU dan berputar otomatis lewat Model Matrix 4×4, sementara kamera dengan position/target/up dapat digerakkan bebas maupun mengorbit target. Perspective dan orthographic projection dapat ditukar saat runtime, lengkap dengan kontrol FOV, preset near/far yang memotong geometry, depth test yang bisa dimatikan untuk memperlihatkan kegagalan painter's algorithm, serta aspect ratio yang dihitung ulang tiap frame dari drawing buffer.",
    tags: ["WebGL2", "View Matrix & lookAt", "Perspective & Orthographic", "FOV & Clipping Plane", "Depth Buffer", "Orbit Camera"],
    status: "available",
  },
  {
    slug: "pertemuan-5",
    pertemuan: 5,
    judul: "Textured and Lit Cube Playground",
    topik: "Lighting, Shading & Texture pada WebGL",
    deskripsi: "Cube dari Pertemuan 4 diberi permukaan: normal per-face maupun per-vertex yang bisa ditukar saat runtime (flat vs smooth shading), Normal Matrix untuk menjaga lighting benar di bawah scale non-uniform, model ambient + diffuse + specular sederhana lewat point light yang bisa digerakkan, serta texture checkerboard procedural dengan filtering dan wrapping yang bisa dibandingkan langsung.",
    tags: ["WebGL2", "Normal & Normal Matrix", "Ambient/Diffuse/Specular", "UV & Texture Sampling", "Filtering & Wrapping", "Delta Time"],
    status: "available",
  },
  {
    slug: "pertemuan-6",
    pertemuan: 6,
    judul: "Three.js Mini Scene",
    topik: "Scene Graph, Material, Lighting & Shadow dengan Three.js",
    deskripsi: "Pindah dari WebGL manual ke Three.js: scene graph berisi box, sphere, torus knot, cone, dan galeri empat material di atas ground, diterangi AmbientLight dan DirectionalLight yang menghasilkan shadow map. Animasi memakai delta time dari THREE.Clock, renderer menyesuaikan ukuran dan projection saat di-resize, dan HUD menampilkan FPS, draw calls, serta triangles. Semua delapan challenge dikerjakan, dari OrthographicCamera, lampu yang mengorbit, tiga tingkat kualitas shadow, sampai kontrol object lewat keyboard.",
    tags: ["Three.js", "Scene Graph", "Material Gallery", "Shadow Map", "Orthographic Camera", "Delta Time"],
    status: "available",
  },
  {
    slug: "pertemuan-7",
    pertemuan: 7,
    judul: "Interactive 3D Prototype",
    topik: "Three.js Interactive 3D Application — Persiapan UTS",
    deskripsi: "Scene Three.js berubah menjadi aplikasi interaktif: hierarchy parent-child dengan THREE.Group yang memperlihatkan beda local dan world transform, material PBR dengan preset roughness × metalness dan galeri 3 × 3, robot GLB buatan sendiri dengan tiga animation clip lewat AnimationMixer, serta raycasting untuk hover dan click selection yang dibedakan dari drag OrbitControls. Environment lighting dari RoomEnvironment, information panel, tata surya hierarkis, dan environment toggle melengkapi tujuh challenge.",
    tags: ["Three.js", "GLB & AnimationMixer", "Raycasting", "PBR", "Scene Hierarchy", "OrbitControls"],
    status: "available",
  },
  {
    slug: "pertemuan-9",
    pertemuan: 9,
    judul: "Hard-Surface Asset: Sci-Fi Crate",
    topik: "Blender Fundamental & 3D Modeling",
    deskripsi: "Awal workflow asset 3D di Blender: Sci-Fi Crate dibangun dari primitive dan blockout, dibentuk di Edit Mode dengan Extrude, Inset, Loop Cut, Bevel, dan Knife, lalu dilengkapi Bevel, Solidify, Mirror, Array, dan Subdivision Surface modifier. Setiap tahap bisa diputar sebagai model 3D lengkap dengan wireframe topology asli, bersama screenshot proses, hasil cleanup, 12 eksperimen wajib, dan tujuh challenge.",
    tags: ["Blender", "Hard-Surface Modeling", "Extrude & Inset", "Loop Cut & Bevel", "Modifier Stack", "Topology"],
    status: "available",
  },
  {
    slug: "pertemuan-10",
    pertemuan: 10,
    judul: "UV-Mapped PBR Asset",
    topik: "Blender Materials, UV & Texturing",
    deskripsi: "Sci-Fi Crate dari Pertemuan 9 diberi seam, di-unwrap, diuji dengan checker, diperbaiki sampai texel density seragam, lalu di-pack ke satu atlas tanpa overlap. Material Principled BSDF memakai lima texture map hasil bake (Base Color, Roughness, Metallic, Normal, Emission) dengan color space yang benar. Viewer menampilkan tiap map dan checker langsung dari GLB, ditambah model Metal Toolbox dari Poly Haven sebelum dan sesudah material PBR dipasang.",
    tags: ["Blender", "UV Mapping", "Texel Density", "Principled BSDF", "PBR Texture", "Color Space"],
    status: "available",
  },
];

export function getPraktikumBySlug(slug: string): PraktikumMeta | undefined {
  return praktikumList.find((item) => item.slug === slug);
}
