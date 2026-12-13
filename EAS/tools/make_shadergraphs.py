"""Generates the two Shader Graph files of the project.

Every node is cloned from a sample graph that ships with Unity's Shader Graph package, so the
JSON format always matches the installed editor; only ids, values, positions and edges change.
Run:  python3 EAS/tools/make_shadergraphs.py
Set UNITY_DATA if the editor is installed somewhere else.
"""
import copy
import glob
import json
import os
import uuid

UNITY_DATA = os.environ.get("UNITY_DATA", os.path.expanduser("~/Unity/Hub/Editor/6000.0.58f2/Editor/Data"))
SAMPLES = os.path.join(UNITY_DATA, "Resources/PackageManager/BuiltInPackages/com.unity.shadergraph/Samples~")
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Assets", "EAS", "Shaders")


def load(path):
    """A .shadergraph file is several JSON objects written one after another."""
    text = open(path, encoding="utf-8-sig").read()
    decoder, i, out = json.JSONDecoder(), 0, []
    while i < len(text):
        if text[i].isspace():
            i += 1
            continue
        obj, i = decoder.raw_decode(text, i)
        out.append(obj)
    return out


def short(obj):
    return obj.get("m_Type", "").split(".")[-1]


def samples():
    """Yields (objects, id -> object) for every readable sample graph."""
    for path in sorted(glob.glob(glob.escape(SAMPLES) + "/**/*.shadergraph", recursive=True)):
        if os.path.isfile(path):
            objs = load(path)
            yield objs, {o["m_ObjectId"]: o for o in objs if "m_ObjectId" in o}


def find(predicate):
    """First sample object matching the predicate, together with its file's id table."""
    for objs, table in samples():
        for obj in objs:
            if predicate(obj, table):
                return obj, table
    raise LookupError("no sample object matches")


class Graph:
    """Collects nodes, properties and edges, then writes one .shadergraph file."""

    def __init__(self, name):
        self.name = name
        self.objects = []
        self.nodes = []
        self.edges = []
        self.properties = []
        self.blocks = {"vertex": [], "fragment": []}

    def uid(self, tag):
        # Deterministic ids: running the script again does not change the files.
        return uuid.uuid5(uuid.NAMESPACE_URL, f"eas/{self.name}/{tag}").hex

    def add_node(self, template, table, x, y):
        """Clones a sample node and its slots; returns {slot display name: (node id, slot id)}."""
        node = copy.deepcopy(template)
        node["m_ObjectId"] = self.uid(f"node{len(self.nodes)}")
        if "m_Group" in node:
            node["m_Group"] = {"m_Id": ""}
        if "m_DrawState" in node:
            node["m_DrawState"]["m_Position"].update({"x": x, "y": y})
        ports, refs = {}, []
        for n, ref in enumerate(node.get("m_Slots", [])):
            slot = copy.deepcopy(table[ref["m_Id"]])
            slot["m_ObjectId"] = self.uid(f"node{len(self.nodes)}slot{n}")
            refs.append({"m_Id": slot["m_ObjectId"]})
            self.objects.append(slot)
            ports[slot["m_DisplayName"]] = (node["m_ObjectId"], slot["m_Id"])
            ports["#" + slot["m_DisplayName"]] = slot  # slot object, used to set constants
        node["m_Slots"] = refs
        self.objects.append(node)
        self.nodes.append(node["m_ObjectId"])
        return ports

    def node(self, kind, x, y):
        return self.add_node(*find(lambda o, t: short(o) == kind), x, y)

    def constant(self, ports, slot_name, *values):
        """Sets the value an unconnected input uses."""
        slot = ports["#" + slot_name]
        for field in ("m_Value", "m_DefaultValue"):
            current = slot[field]
            if isinstance(current, dict):
                keys = [k for k in ("x", "y", "z", "w") if k in current] or ["e00", "e01", "e02", "e03"]
                for i, k in enumerate(keys):
                    current[k] = values[i] if i < len(values) else values[-1]
            else:
                slot[field] = values[0]

    def property(self, reference, label, value, x, y):
        """Exposed material property plus the node that reads it."""
        is_color = isinstance(value, tuple)
        kind = "ColorShaderProperty" if is_color else "Vector1ShaderProperty"
        prop = copy.deepcopy(find(lambda o, t: short(o) == kind)[0])
        prop["m_ObjectId"] = self.uid("prop" + reference)
        prop["m_Guid"] = {"m_GuidSerialized": str(uuid.UUID(self.uid("guid" + reference)))}
        prop["m_Name"] = prop["m_RefNameGeneratedByDisplayName"] = label
        prop["m_DefaultReferenceName"] = prop["m_OverrideReferenceName"] = reference
        prop["m_GeneratePropertyBlock"] = True
        if is_color:
            prop["m_Value"] = dict(zip("rgba", value))
            prop["m_ColorMode"] = 1  # HDR, so the color can exceed 1 and feed Bloom
            prop["isMainColor"] = False
        else:
            prop["m_Value"] = value
            prop["m_FloatType"] = 0
        self.objects.append(prop)
        self.properties.append(prop["m_ObjectId"])

        slot_type = "Vector4MaterialSlot" if is_color else "Vector1MaterialSlot"
        template, table = find(lambda o, t: short(o) == "PropertyNode" and short(t[o["m_Slots"][0]["m_Id"]]) == slot_type)
        ports = self.add_node(template, table, x, y)
        slot = self.objects[-2]
        slot["m_DisplayName"] = label
        self.objects[-1]["m_Property"] = {"m_Id": prop["m_ObjectId"]}
        return (self.objects[-1]["m_ObjectId"], slot["m_Id"])

    def block(self, context, descriptor, y):
        ports = self.add_node(*find(lambda o, t: short(o) == "BlockNode" and o.get("m_SerializedDescriptor") == descriptor), 0, y)
        self.blocks[context].append({"m_Id": self.nodes[-1]})
        return next(v for k, v in ports.items() if not k.startswith("#"))

    def connect(self, out_port, in_port):
        self.edges.append({
            "m_OutputSlot": {"m_Node": {"m_Id": out_port[0]}, "m_SlotId": out_port[1]},
            "m_InputSlot": {"m_Node": {"m_Id": in_port[0]}, "m_SlotId": in_port[1]},
        })

    def save(self, **target_settings):
        """Writes the graph with a URP Unlit target using the given surface settings."""
        root = copy.deepcopy(find(lambda o, t: short(o) == "GraphData")[0])
        category = copy.deepcopy(find(lambda o, t: short(o) == "CategoryData")[0])
        target, table = find(lambda o, t: short(o) == "UniversalTarget" and short(t[o["m_ActiveSubTarget"]["m_Id"]]) == "UniversalUnlitSubTarget")
        sub = copy.deepcopy(table[target["m_ActiveSubTarget"]["m_Id"]])
        target = copy.deepcopy(target)

        category.update({"m_ObjectId": self.uid("category"), "m_ChildObjectList": [{"m_Id": p} for p in self.properties]})
        sub["m_ObjectId"] = self.uid("subtarget")
        target.update({"m_ObjectId": self.uid("target"), "m_Datas": [], "m_ActiveSubTarget": {"m_Id": sub["m_ObjectId"]},
                       "m_AllowMaterialOverride": False, "m_AlphaClip": False, "m_CustomEditorGUI": "", **target_settings})
        root.update({
            "m_ObjectId": self.uid("graph"),
            "m_Properties": [{"m_Id": p} for p in self.properties],
            "m_Keywords": [], "m_Dropdowns": [],
            "m_CategoryData": [{"m_Id": category["m_ObjectId"]}],
            "m_Nodes": [{"m_Id": n} for n in self.nodes],
            "m_GroupDatas": [], "m_StickyNoteDatas": [],
            "m_Edges": self.edges,
            "m_Path": "EAS",
            "m_ActiveTargets": [{"m_Id": target["m_ObjectId"]}],
        })
        root["m_VertexContext"]["m_Blocks"] = self.blocks["vertex"]
        root["m_FragmentContext"]["m_Blocks"] = self.blocks["fragment"]

        os.makedirs(OUT, exist_ok=True)
        path = os.path.join(OUT, self.name + ".shadergraph")
        with open(path, "w", encoding="utf-8") as f:
            f.write("\n\n".join(json.dumps(o, indent=4) for o in [root, category, target, sub] + self.objects) + "\n\n")
        print("wrote", path)


def vertex_blocks(g):
    for i, name in enumerate(("Position", "Normal", "Tangent")):
        g.block("vertex", "VertexDescription." + name, i * 40)


def emission_pulse():
    """Glow = EmissionColor * lerp(PulseMin, 1, sin(time * PulseSpeed) remapped to 0..1)."""
    g = Graph("SG_EmissionPulse")
    time = g.node("TimeNode", -1300, 300)
    speed = g.property("_PulseSpeed", "Pulse Speed", 2.5, -1300, 440)
    scaled = g.node("MultiplyNode", -1100, 340)
    g.connect(time["Time"], scaled["A"])
    g.connect(speed, scaled["B"])
    sine = g.node("SineNode", -900, 340)
    g.connect(scaled["Out"], sine["In"])
    remap = g.node("RemapNode", -720, 340)
    g.connect(sine["Out"], remap["In"])
    g.constant(remap, "In Min Max", -1.0, 1.0)
    g.constant(remap, "Out Min Max", 0.0, 1.0)
    low = g.property("_PulseMin", "Pulse Min", 0.25, -720, 200)
    level = g.node("LerpNode", -480, 260)
    g.connect(low, level["A"])
    g.constant(level, "B", 1.0)
    g.connect(remap["Out"], level["T"])
    color = g.property("_EmissionColor", "Emission Color", (0.6, 2.55, 3.0, 1.0), -480, 140)
    glow = g.node("MultiplyNode", -260, 200)
    g.connect(color, glow["A"])
    g.connect(level["Out"], glow["B"])
    vertex_blocks(g)
    g.connect(glow["Out"], g.block("fragment", "SurfaceDescription.BaseColor", 200))
    g.save(m_SurfaceType=0, m_AlphaMode=0, m_RenderFace=2, m_CastShadows=True)


def hologram():
    """Alpha = scanlines * (fresnel rim + base) * dissolve mask; additive and double sided."""
    g = Graph("SG_Hologram")
    # moving scanlines: sin(worldY * density + time * speed) remapped to 0.2..1
    position = g.node("PositionNode", -1500, 100)
    split = g.node("SplitNode", -1280, 100)
    g.connect(position["Out"], split["In"])
    density = g.property("_ScanDensity", "Scan Density", 120.0, -1280, 240)
    rows = g.node("MultiplyNode", -1080, 140)
    g.connect(split["G"], rows["A"])
    g.connect(density, rows["B"])
    time = g.node("TimeNode", -1280, 340)
    speed = g.property("_ScanSpeed", "Scan Speed", 3.0, -1280, 480)
    drift = g.node("MultiplyNode", -1080, 380)
    g.connect(time["Time"], drift["A"])
    g.connect(speed, drift["B"])
    phase = g.node("AddNode", -880, 240)
    g.connect(rows["Out"], phase["A"])
    g.connect(drift["Out"], phase["B"])
    sine = g.node("SineNode", -700, 240)
    g.connect(phase["Out"], sine["In"])
    scan = g.node("RemapNode", -520, 240)
    g.connect(sine["Out"], scan["In"])
    g.constant(scan, "In Min Max", -1.0, 1.0)
    g.constant(scan, "Out Min Max", 0.2, 1.0)
    # rim light so the sphere reads as a volume
    fresnel = g.node("FresnelNode", -700, 480)
    g.constant(fresnel, "Power", 2.0)
    rim = g.node("AddNode", -460, 480)
    g.connect(fresnel["Out"], rim["A"])
    g.constant(rim, "B", 0.15)
    lines = g.node("MultiplyNode", -260, 340)
    g.connect(scan["Out"], lines["A"])
    g.connect(rim["Out"], lines["B"])
    # dissolve: a pixel stays while its noise value is >= _Dissolve
    noise = g.node("NoiseNode", -700, 700)
    g.constant(noise, "Scale", 30.0)
    dissolve = g.property("_Dissolve", "Dissolve", 0.0, -700, 620)
    mask = g.node("StepNode", -460, 660)
    g.connect(dissolve, mask["Edge"])
    g.connect(noise["Out"], mask["In"])
    alpha = g.node("MultiplyNode", -220, 520)
    g.connect(lines["Out"], alpha["A"])
    g.connect(mask["Out"], alpha["B"])

    color = g.property("_Color", "Color", (0.4, 1.7, 2.0, 1.0), -260, 60)
    vertex_blocks(g)
    g.connect(color, g.block("fragment", "SurfaceDescription.BaseColor", 200))
    g.connect(alpha["Out"], g.block("fragment", "SurfaceDescription.Alpha", 240))
    g.save(m_SurfaceType=1, m_AlphaMode=2, m_RenderFace=0, m_CastShadows=False)


if __name__ == "__main__":
    emission_pulse()
    hologram()
