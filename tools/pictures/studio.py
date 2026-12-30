"""The studio: turns shapes into meshes, lights them and takes the picture (Blender's Cycles, on the processor)."""
import os

import bpy
import numpy as np
from mathutils import Matrix, Vector
from skimage.measure import marching_cubes


STEP = 6


def _distances(f, axes, h):
    """The distance on a fine grid, worked out only near the surface; elsewhere the coarse value is enough for its sign."""
    coarse = [a[::STEP] for a in axes]
    g = np.stack(np.meshgrid(*coarse, indexing="ij"), -1).reshape(-1, 3)
    c = np.concatenate([f(x) for x in np.array_split(g, max(1, len(g) // 400_000))]).reshape([len(a) for a in coarse])
    cells = [len(a) - 1 for a in coarse]
    # a block of STEP cells holds the surface only if one of its corners is within a diagonal of it (with room for soft shapes)
    corners = np.stack([c[i:i + cells[0], j:j + cells[1], k:k + cells[2]] for i in (0, 1) for j in (0, 1) for k in (0, 1)])
    near = (np.abs(corners).min(0) < STEP * h * 1.5) | ((corners.min(0) < 0) & (corners.max(0) > 0))
    vol = np.repeat(np.repeat(np.repeat(c[:-1, :-1, :-1], STEP, 0), STEP, 1), STEP, 2)
    vol = np.pad(vol, ((0, 1), (0, 1), (0, 1)), mode="edge")
    offsets = np.stack(np.meshgrid(*[np.arange(STEP + 1)] * 3, indexing="ij"), -1).reshape(-1, 3)
    blocks = np.argwhere(near) * STEP
    for part in np.array_split(blocks, max(1, len(blocks) * len(offsets) // 400_000)):
        ix = (part[:, None, :] + offsets[None]).reshape(-1, 3)
        p = np.stack([axes[i][ix[:, i]] for i in range(3)], 1)
        vol[ix[:, 0], ix[:, 1], ix[:, 2]] = f(p)
    return vol


def mesh_of(f, cells=150, reach=130.0, least=0.05):
    """Marching cubes in the smallest box that holds the shape, with exact normals from the distance itself."""
    lo, hi = np.full(3, -reach), np.full(3, reach)
    for step in (44, 60):  # close in on the shape
        axes = [np.linspace(lo[i], hi[i], step, dtype=np.float32) for i in range(3)]
        g = np.stack(np.meshgrid(*axes, indexing="ij"), -1).reshape(-1, 3)
        d = f(g)
        size = (hi - lo) / (step - 1)
        near = d < np.linalg.norm(size) * 0.9
        if not near.any():
            near = d <= d.min() + 1e-3
        lo, hi = g[near].min(0) - size * 0.6, g[near].max(0) + size * 0.6
    h = max((hi - lo).max() / cells, least)
    n = np.maximum(np.ceil((hi - lo) / h).astype(int) + 1, 4)
    n = -(-(n - 1) // STEP) * STEP + 1
    axes = [lo[i] + np.arange(n[i], dtype=np.float32) * h for i in range(3)]
    vol = _distances(f, axes, h)
    if vol.min() >= 0 or vol.max() <= 0:
        return None
    v, t, _, _ = marching_cubes(vol, 0.0, spacing=(h, h, h))
    v = (v + lo).astype(np.float32)
    e = np.float32(max(h * 0.35, 0.03))
    nrm = np.stack([f(v + np.eye(3, dtype=np.float32)[i] * e) - f(v - np.eye(3, dtype=np.float32)[i] * e) for i in range(3)], 1)
    ln = np.linalg.norm(nrm, axis=1, keepdims=True)
    return v, t, nrm / np.maximum(ln, 1e-9)


def srgb(c):
    v = np.array([int(c[i:i + 2], 16) / 255 for i in (1, 3, 5)])
    return tuple(np.where(v <= 0.04045, v / 12.92, ((v + 0.055) / 1.055) ** 2.4)) + (1.0,)


_materials = {}
_textures = []  # what depends on the size of the picture: set when the picture is taken


def material(m):
    key = repr(sorted((k, v) for k, v in m.items()))
    if key in _materials:
        return _materials[key]
    mt = bpy.data.materials.new("m")
    mt.use_nodes = True
    nt = mt.node_tree
    b = nt.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = srgb(m["color"])
    b.inputs["Roughness"].default_value = m["rough"]
    b.inputs["Metallic"].default_value = m["metal"]
    b.inputs["Coat Weight"].default_value = m["coat"]
    b.inputs["Coat Roughness"].default_value = 0.05
    if m["soft"]:
        b.inputs["Subsurface Weight"].default_value = m["soft"]
        b.inputs["Subsurface Radius"].default_value = (1.0, 0.85, 0.75)
        _textures.append((b.inputs["Subsurface Scale"], lambda mm, px: 1.6 * mm))
    if m["clear"]:
        b.inputs["Transmission Weight"].default_value = m["clear"]
        b.inputs["IOR"].default_value = 1.46
    if m["skin"] in ("leather", "fabric"):  # fibres catch the light at the edge
        b.inputs["Sheen Weight"].default_value = 0.35
        b.inputs["Sheen Roughness"].default_value = 0.35
    if m.get("glow"):
        b.inputs["Emission Color"].default_value = srgb(m["color"])
        b.inputs["Emission Strength"].default_value = m["glow"]
    skin(nt, b, m)
    _materials[key] = mt
    return mt


def skin(nt, b, m):
    """The fine texture of what a part is made of, in millimetres, never finer than the picture can show."""
    if not m["grain"] and m["skin"] != "mesh":
        return
    def node(kind, **inputs):
        n = nt.nodes.new("ShaderNode" + kind)
        for k, v in inputs.items():
            n.inputs[k].default_value = v
        return n
    link = nt.links.new
    at = node("TexCoord").outputs["Object"]
    size = {"plastic": 0.24, "rubber": 0.35, "leather": 0.42, "fabric": 0.30, "metal": 0.16, "mesh": 0.30}[m["skin"]]
    fine = {"plastic": 1.35, "rubber": 1.4, "leather": 1.7, "fabric": 1.2, "metal": 1.2, "mesh": 1.4}[m["skin"]]
    wave = lambda px: max(size, fine / px)  # px: pixels in a millimetre
    if m["skin"] == "leather":  # small cells with soft creases between them
        tex = node("TexVoronoi")
        tex.feature = "SMOOTH_F1"
        height = tex.outputs["Distance"]
        _textures.append((tex.inputs["Scale"], lambda mm, px: 1 / wave(px)))
    else:
        tex = node("TexNoise", Detail=1.5, Roughness=0.6)
        height = tex.outputs["Fac"]
        _textures.append((tex.inputs["Scale"], lambda mm, px: 0.8 / wave(px)))
    if m["skin"] == "metal":  # brushed: long in one direction
        long = node("Mapping")
        long.inputs["Scale"].default_value = (0.10, 0.10, 2.4)
        link(at, long.inputs["Vector"])
        link(long.outputs["Vector"], tex.inputs["Vector"])
        b.inputs["Anisotropic"].default_value = 0.45
    else:
        link(at, tex.inputs["Vector"])
    # The same texture makes the surface a little uneven in shine too
    shine = node("MapRange")
    shine.inputs["From Min"].default_value, shine.inputs["From Max"].default_value = 0.25, 0.75
    shine.inputs["To Min"].default_value, shine.inputs["To Max"].default_value = m["rough"] * 0.88, min(1.0, m["rough"] * 1.14)
    link(height, shine.inputs["Value"])
    link(shine.outputs["Result"], b.inputs["Roughness"])
    bump = node("Bump", Strength=1.0)
    _textures.append((bump.inputs["Distance"], lambda mm, px: m["grain"] * wave(px) * mm * 1.3))
    link(height, bump.inputs["Height"])
    if m["skin"] == "mesh":  # round holes in rows, seen from the axis
        flat = node("Mapping")
        flat.vector_type = "TEXTURE"
        flat.inputs["Rotation"].default_value = Vector(m["axis"] or (0, 0, 1)).to_track_quat("Z", "Y").to_euler()
        link(at, flat.inputs["Vector"])
        dots = node("TexVoronoi", Randomness=0.0)
        dots.voronoi_dimensions = "2D"
        link(flat.outputs["Vector"], dots.inputs["Vector"])
        _textures.append((dots.inputs["Scale"], lambda mm, px: 1 / max(0.62, 4.2 / px)))
        hole = node("MapRange")
        hole.inputs["From Min"].default_value, hole.inputs["From Max"].default_value = 0.26, 0.36
        link(dots.outputs["Distance"], hole.inputs["Value"])
        dark = node("Mix")
        dark.data_type = "RGBA"
        dark.inputs[6].default_value, dark.inputs[7].default_value = (0.004, 0.004, 0.005, 1), b.inputs["Base Color"].default_value[:]
        link(hole.outputs["Result"], dark.inputs[0])
        link(dark.outputs[2], b.inputs["Base Color"])
    link(bump.outputs["Normal"], b.inputs["Normal"])
    if m["coat"] > 0.5:  # the lacquer over it is smooth
        smooth = node("NewGeometry")
        link(smooth.outputs["Normal"], b.inputs["Coat Normal"])


def softbox(name, at, look, size, power, fade=3.0):
    """A studio light behind a cloth: bright in the middle and fading to its edges, so its reflection has no hard border."""
    d = bpy.data.lights.new(name, "AREA")
    d.shape, d.size, d.size_y, d.energy = "RECTANGLE", size[0], size[1], power
    d.use_nodes = True
    nt = d.node_tree
    glow = nt.nodes["Emission"]
    uv, xyz = nt.nodes.new("ShaderNodeNewGeometry"), nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(uv.outputs["Parametric"], xyz.inputs[0])
    out = None
    for axis in "XY":  # 1 - |2u - 1| ** fade, for both directions
        def math(op, a, b=None):
            n = nt.nodes.new("ShaderNodeMath")
            n.operation = op
            for i, v in enumerate((a, b)):
                if isinstance(v, (int, float)):
                    n.inputs[i].default_value = v
                elif v is not None:
                    nt.links.new(v, n.inputs[i])
            return n.outputs[0]
        side = math("ABSOLUTE", math("SUBTRACT", math("MULTIPLY", xyz.outputs[axis], 2.0), 1.0))
        fall = math("SUBTRACT", 1.0, math("POWER", side, fade))
        out = fall if out is None else math("MULTIPLY", out, fall)
    nt.links.new(math("MULTIPLY", out, 1.6), glow.inputs["Strength"])
    o = bpy.data.objects.new(name, d)
    o.location = at
    o.rotation_euler = (Vector(look) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(o)
    return o


def new_studio(samples=64, light=0.5, clear=False):
    """light is how light the subject is, 0 to 1: a white one shows its shape by shadow, a black one by what it mirrors."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _materials.clear()
    _textures.clear()
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    dark = max(0.0, 1 - light / 0.22)
    pale = min(1.0, light / 0.75)
    s.cycles.samples = samples * (2 if clear else 1)  # the denoiser leaves see-through parts alone
    s.cycles.use_adaptive_sampling = True
    s.cycles.adaptive_threshold = 0.02
    s.cycles.use_denoising = True
    s.cycles.denoiser = "OPENIMAGEDENOISE"
    s.cycles.denoising_input_passes = "RGB_ALBEDO_NORMAL"
    s.cycles.max_bounces = 9 if clear else 5
    s.cycles.transmission_bounces = 9
    s.render.threads_mode = "FIXED"
    s.render.threads = int(os.environ.get("SAMAAT_THREADS", os.cpu_count()))
    s.render.film_transparent = True
    s.cycles.film_transparent_glass = True
    s.render.use_persistent_data = False
    s.render.image_settings.file_format = "OPEN_EXR"  # the light itself; developed() makes the picture of it
    s.render.image_settings.color_mode = "RGBA"
    s.render.image_settings.color_depth = "32"
    w = bpy.data.worlds.new("w")
    s.world = w
    w.use_nodes = True
    # A dim room, darker below: the shadows stay shadows
    nt, sky = w.node_tree, w.node_tree.nodes["Background"]
    coord, xyz, ramp = nt.nodes.new("ShaderNodeTexCoord"), nt.nodes.new("ShaderNodeSeparateXYZ"), nt.nodes.new("ShaderNodeMapRange")
    ramp.inputs["From Min"].default_value, ramp.inputs["From Max"].default_value = -0.5, 0.8
    room = 0.13 + 0.09 * pale + 0.06 * dark
    ramp.inputs["To Min"].default_value, ramp.inputs["To Max"].default_value = room * 0.35, room * 1.7
    nt.links.new(coord.outputs["Generated"], xyz.inputs[0])
    nt.links.new(xyz.outputs["Z"], ramp.inputs["Value"])
    nt.links.new(ramp.outputs["Result"], sky.inputs[1])
    sky.inputs[0].default_value = (0.80, 0.88, 1.0, 1)
    # Sizes are for a subject about 10 units across: everything is scaled to that, so all models get the same light.
    key = softbox("key", (-11, -11, 12), (0, 0, 0.5), (9, 9), 2500 + 900 * pale + 900 * dark)
    key.data.color = (1.0, 0.97, 0.93)
    # Tall and narrow, for the long reflections along the edges of anything shiny
    softbox("left", (-13, -5, 1), (0, 0, 0), (2.4, 17), 260 + 60 * pale + 520 * dark, 2.0)
    softbox("right", (12, -8, 2), (0, 0, 0), (2.4, 17), 330 + 120 * pale + 700 * dark, 2.0)
    softbox("top", (0, 3, 14), (0, 0, 0), (16, 5), 620 + 300 * dark)
    for name, at, size in (("rim left", (-11, 11, 5), (5, 16)), ("rim right", (10, 11, 6), (6, 16))):
        softbox(name, at, (0, 0, 0), size, 1700 + 2600 * dark, 2.0).data.color = (0.90, 0.95, 1.0)
    # What a table would throw back from below, soft; nothing mirrors it: on a glossy case it would look like a blank label
    under = softbox("under", (2, -9, -11), (0, 0, 0), (12, 6), 110 + 140 * pale + 170 * dark)
    under.visible_glossy = False
    cam = bpy.data.cameras.new("cam")
    cam.lens = 110
    o = bpy.data.objects.new("cam", cam)
    s.collection.objects.link(o)
    s.camera = o


def tone(x, knee=0.55):
    """Straight up to the knee, then a soft shoulder, as on film: highlights roll off and keep their colour."""
    return np.where(x < knee, x, knee + (1 - knee) * (1 - np.exp(-(np.maximum(x, knee) - knee) / (1 - knee))))


def settled(alpha):
    """Takes the noise out of see-through parts and leaves every edge as it is."""
    a = alpha[..., 0]
    p = np.pad(a, 1, mode="edge")
    around = np.sort(np.stack([p[1 + i:p.shape[0] - 1 + i, 1 + j:p.shape[1] - 1 + j] for i in (-1, 0, 1) for j in (-1, 0, 1)]), 0)
    inside = (around[0] > 0.02) & (around[8] < 0.995)
    return np.where(inside, around[2:7].mean(0), a)[..., None]


def developed(exr, exposure=1.0):
    """The rendered light as a picture: an array of 8 bit rgba, colours not multiplied by alpha."""
    im = bpy.data.images.load(exr)
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    bpy.data.images.remove(im)
    a = a.reshape(h, w, 4)[::-1]
    alpha = np.clip(a[..., 3:], 0, 1)
    alpha = settled(alpha)
    c = tone(np.maximum(a[..., :3] / np.maximum(alpha, 1e-4), 0) * exposure)
    c = np.where(c <= 0.0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - 0.055)
    return (np.concatenate([np.clip(c, 0, 1), alpha], -1) * 255 + 0.5).astype(np.uint8)


def model(parts, cells=200, least=0.1):
    """The meshes of the parts, to be put in one or more pictures; None for a part of which nothing is left."""
    return [None if r is None else (*r, m) for r, m in ((mesh_of(f, cells, least=least), m) for f, m in parts)]


def mirrored(meshes, parts):
    """The other side of a pair; parts gives the materials, which may differ (the mark for left and right)."""
    s = np.array([-1, 1, 1], np.float32)
    return [None if mesh is None else (mesh[0] * s, mesh[1][:, ::-1], mesh[2] * s, m) for mesh, (_, m) in zip(meshes, parts)]


def put(meshes, place=None):
    """Adds meshes to the scene; place is a 4x4 matrix. Returns some of their points, for framing."""
    pts = []
    place = Matrix.Identity(4) if place is None else place
    for v, t, nrm, m in filter(None, meshes):
        me = bpy.data.meshes.new("p")
        me.vertices.add(len(v))
        me.vertices.foreach_set("co", v.ravel())
        me.loops.add(len(t) * 3)
        me.loops.foreach_set("vertex_index", t.astype(np.int32).ravel())
        me.polygons.add(len(t))
        me.polygons.foreach_set("loop_start", np.arange(0, len(t) * 3, 3, dtype=np.int32))
        me.update()
        me.polygons.foreach_set("use_smooth", np.ones(len(t), bool))
        me.normals_split_custom_set_from_vertices(nrm)
        me.materials.append(material(m))
        o = bpy.data.objects.new("p", me)
        o.matrix_world = place
        o.visible_shadow = not m["clear"]  # light goes through clear plastic
        bpy.context.scene.collection.objects.link(o)
        mw = np.array(place)
        pts.append(v[:: max(1, len(v) // 3000)] @ mw[:3, :3].T + mw[:3, 3])
    return np.vstack(pts)


def camera_axes(yaw, pitch):
    a, b = np.radians(yaw), np.radians(pitch)
    back = np.array([np.sin(a) * np.cos(b), -np.cos(a) * np.cos(b), np.sin(b)])
    right = np.array([np.cos(a), np.sin(a), 0])
    return right, np.cross(back, right), back


def frame(points, yaw=0.0, pitch=12.0, half_size=None, centre=None):
    """How large the points are in the picture, and their middle."""
    q = points @ np.stack(camera_axes(yaw, pitch), 1)
    lo, hi = q.min(0), q.max(0)
    return (max(hi[0] - lo[0], hi[1] - lo[1]) / 2 if half_size is None else half_size), ((lo + hi) / 2 if centre is None else centre)


def shoot(path, points, px, yaw=0.0, pitch=12.0, fill=0.94, half_size=None, centre=None):
    """Frames the points (or a given half size, so two pictures line up) and renders."""
    s = bpy.context.scene
    right, up, back = camera_axes(yaw, pitch)
    hs, mid = frame(points, yaw, pitch, half_size, centre)
    k = 5.0 / hs  # the subject becomes 10 units across
    for where, value in _textures:
        where.default_value = value(k, px * fill / 2 / hs)
    root = bpy.data.objects.new("root", None)
    s.collection.objects.link(root)
    for o in list(s.collection.objects):
        if o.type == "MESH" and o.parent is None:
            o.parent = root
    c = right * mid[0] + up * mid[1] + back * mid[2]
    rot = Matrix((right, -back, up)).to_4x4()  # the camera stays put; the subject turns
    root.matrix_world = Matrix.Scale(k, 4) @ rot @ Matrix.Translation(-Vector(c))
    cam = s.camera
    dist = 5.0 / fill / np.tan(cam.data.angle / 2)
    cam.location = (0, -dist, 0)
    cam.rotation_euler = (np.pi / 2, 0, 0)
    s.render.resolution_x = s.render.resolution_y = px
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)
    return hs, mid
