"""Read the prefabs of the official mech pack: transforms, skinned meshes, materials and legacy clips."""
from pathlib import Path
import numpy as np
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler


def vec(v):
    return np.array([v.x, v.y, v.z], float)


def quat(q):
    return np.array([q.x, q.y, q.z, q.w], float)


def spin(q):
    x, y, z, w = q/np.linalg.norm(q)
    return np.array([[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)],
                     [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)],
                     [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]])


def trs(p, q, s):
    m = np.eye(4)
    m[:3, :3] = spin(q)*s
    m[:3, 3] = p
    return m


class Curve:
    """Unity's cubic Hermite keys. A key with an infinite slope holds the value of the key before it."""
    def __init__(self, keys, parts):
        self.t = np.array([k.time for k in keys])
        get = (lambda v: np.array([getattr(v, c) for c in parts])) if len(parts) > 1 else (lambda v: np.array([v]))
        self.v, self.a, self.b = (np.array([get(getattr(k, n)) for k in keys]) for n in ('value', 'inSlope', 'outSlope'))

    def at(self, t):
        if t <= self.t[0] or len(self.t) == 1:
            return self.v[0]
        if t >= self.t[-1]:
            return self.v[-1]
        i = int(np.searchsorted(self.t, t, 'right'))-1
        d = self.t[i+1]-self.t[i]
        u = (t-self.t[i])/d
        m0, m1 = self.b[i]*d, self.a[i+1]*d
        out = (2*u**3-3*u**2+1)*self.v[i]+(u**3-2*u**2+u)*m0+(3*u**2-2*u**3)*self.v[i+1]+(u**3-u**2)*m1
        return np.where(np.isfinite(out), out, self.v[i])


class Clip:
    def __init__(self, raw):
        self.name, self.length = raw.m_Name, 0
        self.rate = raw.m_SampleRate
        self.turn, self.move, self.size = {}, {}, {}
        for c in raw.m_RotationCurves:
            self.turn[c.path] = Curve(c.curve.m_Curve, 'xyzw')
        for c in raw.m_PositionCurves:
            self.move[c.path] = Curve(c.curve.m_Curve, 'xyz')
        for c in raw.m_ScaleCurves:
            self.size[c.path] = Curve(c.curve.m_Curve, 'xyz')
        self.packed = len(raw.m_CompressedRotationCurves)
        self.muscle = raw.m_MuscleClipSize if hasattr(raw, 'm_MuscleClipSize') else 0
        for group in (self.turn, self.move, self.size):
            for c in group.values():
                self.length = max(self.length, c.t[-1])


class Prefab:
    def __init__(self, path):
        self.env = UnityPy.load(str(path))
        self.nodes, self.parent, self.kids, self.owner, self.on = {}, {}, {}, {}, {}
        for o in self.env.objects:
            if o.type.name == 'Transform':
                t = o.read()
                g = t.m_GameObject.read()
                self.nodes[o.path_id] = (g.m_Name, vec(t.m_LocalPosition), quat(t.m_LocalRotation), vec(t.m_LocalScale))
                self.on[o.path_id] = bool(g.m_IsActive)
                self.owner[t.m_GameObject.path_id] = o.path_id
                self.kids[o.path_id] = [c.m_PathID for c in t.m_Children]
                self.parent[o.path_id] = t.m_Father.m_PathID
        self.root = next(k for k in self.nodes if self.parent[k] not in self.nodes)
        self.clips = {}
        for o in self.env.objects:
            if o.type.name == 'AnimationClip':
                c = Clip(o.read())
                self.clips[c.name] = c

    def name(self, k):
        return self.nodes[k][0]

    def path(self, k, top):
        parts = []
        while k != top:
            parts.append(self.name(k))
            k = self.parent[k]
        return '/'.join(reversed(parts))

    def find(self, name):
        return next((k for k in self.nodes if self.name(k) == name), None)

    def below(self, k):
        yield k
        for c in self.kids[k]:
            if c in self.nodes:
                yield from self.below(c)

    def parts(self, kind):
        """Pairs of node and component."""
        for o in self.env.objects:
            if o.type.name == kind:
                c = o.read()
                node = self.owner.get(c.m_GameObject.path_id)
                if node is not None:
                    yield node, c

    def animator(self):
        """The node whose legacy Animation component plays the clips. Curve paths start below it."""
        return next((k for k, _ in self.parts('Animation')), self.root)

    def pose(self, clip=None, t=0, top=None):
        """World matrix of every node, relative to the prefab root."""
        top = top if top is not None else self.animator()
        out = {}

        def walk(k, m):
            _, p, q, s = self.nodes[k]
            if clip is not None and k != top and self.inside(k, top):
                path = self.path(k, top)
                p = clip.move[path].at(t) if path in clip.move else p
                q = clip.turn[path].at(t) if path in clip.turn else q
                s = clip.size[path].at(t) if path in clip.size else s
            out[k] = m@trs(p, q, s)
            for c in self.kids[k]:
                if c in self.nodes:
                    walk(c, out[k])
        walk(self.root, np.eye(4))
        return out

    def inside(self, k, top):
        while k in self.nodes:
            if k == top:
                return True
            k = self.parent[k]
        return False


class Shape:
    """Vertices, normals, uv, triangles per submesh, and up to four weights with their bind poses."""
    def __init__(self, mesh, bones=()):
        h = MeshHandler(mesh)
        h.process()
        self.name = mesh.m_Name
        self.v = np.array(h.m_Vertices, float)[:, :3]
        self.n = np.array(h.m_Normals, float)[:, :3] if h.m_Normals else np.zeros_like(self.v)
        self.uv = np.array(h.m_UV0, float)[:, :2] if h.m_UV0 else np.zeros((len(self.v), 2))
        self.faces = [np.array(f, int).reshape(-1, 3) for f in h.get_triangles()]
        self.bones = list(bones)
        self.bind = [np.array([[getattr(m, f'e{r}{c}') for c in range(4)] for r in range(4)]) for m in mesh.m_BindPose]
        if h.m_BoneWeights:
            self.w, self.i = np.array(h.m_BoneWeights, float), np.array(h.m_BoneIndices, int)
        else:
            self.w = self.i = None

    def skinned(self, world):
        if self.w is None:
            return None
        mats = np.array([world[b]@m for b, m in zip(self.bones, self.bind)])
        v = np.c_[self.v, np.ones(len(self.v))]
        moved = np.einsum('nkij,nj->nki', mats[self.i], v)
        return np.einsum('nk,nki->ni', self.w, moved)[:, :3]


def skins(prefab):
    for node, c in prefab.parts('SkinnedMeshRenderer'):
        try:
            mesh = c.m_Mesh.read()
        except Exception:
            continue  # The infantry arms sit in another bundle and stay hidden on a mech.
        names = []
        for m in c.m_Materials:
            try:
                names.append(m.read().m_Name)
            except Exception:
                names.append('')
        yield node, names, Shape(mesh, [b.path_id for b in c.m_Bones])


def solids(prefab):
    looks = {k: c for k, c in prefab.parts('MeshRenderer')}
    for node, c in prefab.parts('MeshFilter'):
        if node not in looks:
            continue
        try:
            mesh = c.m_Mesh.read()
        except Exception:
            continue
        names = []
        for m in looks[node].m_Materials:
            try:
                names.append(m.read().m_Name)
            except Exception:
                names.append('')
        yield node, names, Shape(mesh)


def picture(path):
    env = UnityPy.load(str(path))
    return next((o.read() for o in env.objects if o.type.name == 'Texture2D'), None)
