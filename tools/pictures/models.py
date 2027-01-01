"""What each model looks like, in a few words: its kind, a colour it is sold in, its finish and the form of its case.

Written from the makers' own descriptions and from reviews, in words. No product picture was traced or copied, and no logo is drawn.
Something wrong? Change the line and run `python render.py <id>`.

Kinds: stem, pebble, live, clip, hook, loop (earbuds, see shapes.py), headset, neckband.
"""

BLACK, INK, GRAPHITE, GREY = "#222327", "#1a1b1f", "#3a3d43", "#85898f"
WHITE, IVORY, SILVER, SAND = "#f3f3f0", "#e9e4d8", "#c9ccd0", "#d8c8b0"
COPPER, GOLD, STEEL, ROSE = "#b8805a", "#c9a56a", "#a9adb3", "#d9a9a0"

M = {}

# Makers have a hand of their own: how the head sits, how it meets the stem, how thick the stem is. A model's own line wins.
FAMILY = {
    "bose.": dict(head="full", neck=9, offset=2.6),
    "earfun.": dict(head="long", neck=4, offset=4.8),
    "honor.": dict(head="slim", neck=3, width=3.1),
    "huawei.freebuds-pro": dict(head="tall", neck=3, width=3.9, offset=3.6),
    "huawei.": dict(head="round", neck=5, width=3.3),
    "jbl.": dict(head="full", neck=3, width=3.6, offset=5.0),
    "nothing.cmf": dict(head="round", neck=2.5, offset=4.6),
    "nothing.": dict(head="plain", neck=3),
    "oneplus.nord": dict(head="long", neck=6, width=3.8, offset=5.0),
    "oneplus.": dict(head="tall", neck=6, width=3.6, offset=4.6),
    "oppo.": dict(head="slim", neck=6, width=3.2, offset=3.8),
    "qcy.": dict(head="round", neck=3, width=3.6, offset=4.6),
    "realme.": dict(head="plain", neck=5, width=3.7, offset=4.8),
    "samsung.": dict(head="slim", neck=2, offset=4.0),
    "soundcore.": dict(head="long", neck=5, width=3.4, offset=5.2),
    "soundpeats.": dict(head="full", neck=5, width=3.2, offset=4.4),
}


def family(id):
    return next((v for k, v in FAMILY.items() if id.startswith(k)), {})


def add(id, kind, color, case=None, **k):
    if kind == "stem":
        k = {**family(id), **k}
    c = dict(form="pebble", color=color, finish=k.get("finish", "satin"))
    c.update(case or {})
    M[id] = dict(kind=kind, color=color, case=None if kind in ("headset", "neckband", "bone") else c, **k)


def stem(id, color, case=None, **k): add(id, "stem", color, case, **k)
def half_open(id, color, case=None, **k): add(id, "stem", color, case, tip=None, **k)
def pebble(id, color, case=None, **k): add(id, "pebble", color, case, **k)
def clip(id, color, case=None, **k): add(id, "clip", color, case, **k)
def hook(id, color, case=None, **k): add(id, "hook", color, case, **k)
def over(id, color, **k): add(id, "headset", color, **k)
def neck(id, color, **k): add(id, "neckband", color, **k)


FLAT = dict(size=(33, 20, 13.5))          # low and wide
TALL = dict(form="tall")                  # taller than wide
SQUARE = dict(form="box")                 # a square with round corners
EGG = dict(size=(29, 24, 13), power=2.5)  # rounder all over
SLIM = dict(size=(32, 22, 10.5), power=3.8)
SLIDE = dict(opening="slide", size=(29, 25, 13), split=0.45)

# 1MORE, boAt
over("1more.sonoflow", BLACK, ring=COPPER, cup="oval", arm="yoke")
over("1more.sonoflow-s", BLACK, cup="oval", arm="broad", ring=STEEL)
stem("boat.nirvana-lucid", "#4a4e54", dict(FLAT, finish="metal"), finish="pearl", stem="flat", length=17, width=4.0, face=("#2a2c30", "gloss"))

# Bose
over("bose.nc-700", BLACK, cup="tall", arm="stick", armc="#2b2d31", arm_finish="metal", finish="satin", band="slim", round=11)
pebble("bose.qc-earbuds", IVORY, dict(size=(38, 21, 15), power=3.6), shape="oval", size=1.12, finish="matte", face=("#dcd6c8", "satin"), disc=0.8, wing="#e2dccd")
stem("bose.qc-earbuds-2", BLACK, dict(TALL, size=(24, 27, 12)), stem="blade", length=13, width=4.2, finish="matte", face=("#26282c", "satin"))
stem("bose.qc-ultra-earbuds-2", "#4a2f40", dict(TALL, size=(24, 27, 12)), stem="blade", length=13, width=4.2, finish="satin", face=("#8d6b7f", "metal"))
over("bose.qc-headphones", BLACK, cup="oval", arm="broad", band="wide", band_finish="matte", finish="satin", cushion=0.80, deep=19)
over("bose.qc-headphones-2", "#7f9a88", cup="oval", arm="broad", pad="#8aa593", band="slim", finish="satin")
over("bose.qc-ultra-headphones", "#d5cbbb", cup="oval", arm="broad", armc="#c9bfae", arm_finish="metal", pad="#d8cfc0")
over("bose.qc-ultra-headphones-2", "#39314a", cup="oval", arm="broad", armc="#6b5f86", arm_finish="metal", pad="#332c43", finish="satin")
over("bose.qc35", "#b9bcc0", cup="oval", arm="broad", pad="#8f9398", finish="satin")
over("bose.qc35-ii", BLACK, cup="oval", arm="broad", finish="matte")
over("bose.qc45", "#eceae4", cup="oval", arm="broad", pad="#dedbd3", finish="matte")
pebble("bose.sport-earbuds", "#2d4c66", dict(size=(35, 20, 14)), shape="oval", size=1.02, finish="matte", face=("#3a5f7e", "gloss"), disc=0.75, wing="#2a465e")
clip("bose.ultra-open-earbuds", "#e8e6e0", dict(TALL, size=(22, 24, 12)), back="bar", ball_shape="block", bridge=1.9, rear="#d5d3cc", finish="satin")

# Cambridge Audio, Denon, EarFun, EDIFIER
stem("cambridge-audio.melomania-a100", BLACK, dict(SLIM), stem="flat", length=19, face=("#5a5f66", "metal"), finish="satin")
pebble("denon.perl-pro", INK, dict(size=(33, 21, 15), power=2.6, finish="gloss"), shape="round", size=1.12, finish="matte", face=("#1f2125", "gloss"), disc=0.92, ring="#3a3d42")
stem("earfun.air-pro-4", BLACK, dict(size=(30, 23, 13), finish="matte"), stem="flat", length=23, face=("#30343a", "gloss"), finish="satin")
stem("earfun.air-pro-4-plus", BLACK, dict(size=(30, 25, 13), finish="satin", band=COPPER), stem="flat", length=24, face=("#8a5f45", "metal"), finish="gloss")
stem("earfun.air-pro-4i", BLACK, dict(form="box", size=(26, 25, 14), finish="matte"), stem="round", length=17, finish="satin")
stem("earfun.air-s", "#26282c", dict(EGG, finish="matte"), stem="taper", length=16, width=3.8, finish="satin", ring=STEEL)
pebble("earfun.free-pro-3", "#5b4a43", dict(size=(32, 19, 14), finish="matte"), shape="oval", size=0.9, wing="#4a3c36", face=(COPPER, "metal"), disc=0.6)
over("earfun.tune-pro", BLACK, cup="round", arm="yoke", ring=GREY)
stem("edifier.x5-pro", WHITE, dict(EGG, finish="gloss"), stem="taper", length=20, finish="gloss", tip="#7fa8d8")

# HONOR
stem("honor.earbuds-2", WHITE, dict(size=(29, 24, 12), finish="gloss"), stem="flat", length=22, finish="gloss", face=("#e3e5e8", "pearl"))
stem("honor.earbuds-2-lite", WHITE, dict(size=(29, 23, 13), finish="gloss"), stem="rod", length=22, finish="gloss")
stem("honor.earbuds-2-se", BLACK, dict(size=(29, 23, 13), finish="gloss"), stem="rod", length=22, finish="gloss")
stem("honor.earbuds-3-pro", "#8e939a", dict(TALL, size=(25, 26, 12), finish="pearl"), stem="blade", length=17, width=4.0, finish="pearl", half=True, face=("#c9cdd2", "metal"))
stem("honor.earbuds-s2", "#ecebe6", dict(size=(28, 25, 12), finish="satin"), stem="flat", length=20, finish="satin")
stem("honor.earbuds-x10-pro", "#b4b8be", dict(size=(30, 23, 12.5), finish="pearl"), stem="taper", length=21, finish="pearl", cap=SILVER)

# HUAWEI
half_open("huawei.freebuds-3", INK, dict(form="disc", finish="gloss"), stem="round", length=25, finish="gloss", ring="#3b3e43")
stem("huawei.freebuds-4i", "#b81f2c", dict(form="tall", size=(22, 27, 12), finish="gloss"), stem="rod", length=22, finish="gloss", tip="#efefec")
stem("huawei.freebuds-5i", "#a9bdd6", dict(EGG, finish="satin"), stem="flat", length=19, finish="satin", tip="#e7ebf0")
stem("huawei.freebuds-6i", "#c4b5de", dict(size=(28, 24, 13), power=2.4), stem="flat", length=19, finish="gloss", tip="#efecf5", ring="#ded6ee")
half_open("huawei.freebuds-7", "#e07b45", dict(EGG, finish="matte"), stem="flat", length=23, width=3.0, finish="gloss", ring=SILVER)
stem("huawei.freebuds-7i", "#eebfc7", dict(size=(27, 24, 13), power=2.4), stem="flat", length=17, finish="gloss", tip="#f7ecee")
stem("huawei.freebuds-pro-4", "#2f4b43", dict(size=(32, 23, 12), power=2.6, finish="leather", band=GOLD), stem="square", length=20, finish="pearl", face=("#4a6e63", "metal"), cap=GOLD)
stem("huawei.freebuds-pro-5", "#3a567f", dict(size=(32, 23, 12), power=2.6, finish="leather", led="#cfe0ff"), stem="square", length=18, finish="pearl", face=("#6c8bb8", "metal"), cap=SILVER)
half_open("huawei.freebuds-se", "#a8c0da", dict(TALL, size=(21, 27, 12)), stem="flat", length=20, finish="gloss")
half_open("huawei.freebuds-se-2", "#c3d3ea", dict(EGG, size=(26, 23, 13)), stem="round", length=21, width=3.1, finish="gloss")
stem("huawei.freebuds-se-4-anc", BLACK, dict(size=(28, 23, 12.5), color="#6f8fbc"), stem="taper", length=21, finish="satin")
clip("huawei.freeclip", "#b49fdb", dict(size=(27, 24, 13), power=2.8), back="bean", bridge=1.7, finish="gloss")
clip("huawei.freeclip-2", "#4c648c", dict(form="box", size=(25, 25, 12), finish="leather"), back="ball", bridge=1.8, finish="gloss", arm="#5d759d", arm_finish="matte")
neck("huawei.freelace-pro", "#2e4c43", finish="satin", ring=SILVER, neck=2.6)
neck("huawei.freelace-pro-2", BLACK, finish="satin", ring=GOLD, neck=2.6)

# MOONDROP, oraimo, JBL
pebble("jbl.live-buds-3", "#8a80b6", dict(size=(32, 24, 13), screen=True, finish="satin"), shape="round", size=0.95, finish="satin", face=("#a79ed0", "metal"), disc=0.72)
stem("jbl.wave-beam-2", WHITE, dict(size=(32, 21, 12), power=4), stem="blade", length=20, finish="matte", dot="#e8622c")
over("moondrop.edge", "#eeeeec", cup="round", arm="yoke", armc=SILVER, arm_finish="metal", pad="#e2e2df", finish="satin", face=("#d9dbdd", "metal"), disc=0.6)
clip("moondrop.pill", BLACK, dict(form="tube", size=(30, 14, 14), clear=True, inner="#1b1c1f"), back="bean", ball=5.2, bridge=1.5, finish="gloss", ring=STEEL)
pebble("moondrop.pudding", "#efcb55", dict(size=(29, 24, 14), power=2.4, finish="satin"), shape="round", size=0.92, finish="gloss", tip="#fbf6e2")
stem("moondrop.space-travel-2", "#e8763a", dict(form="box", size=(29, 19, 15), color="#efede8", finish="satin", opening="none", lidless=True), stem="square", length=17, width=4.0, head="round", neck=2, finish="satin", face=("#f3f1ec", "satin"))
stem("oraimo.freepods-4", "#3f5d8c", dict(EGG, finish="satin"), stem="taper", length=21, finish="satin", ring=SILVER)

stem("jbl.tune-beam-2", "#5a7fb5", dict(size=(33, 21, 13), power=4, finish="matte"), stem="blade", length=20, finish="matte", dot="#e8622c")
stem("jbl.tune-230nc-tws", "#26282d", dict(size=(35, 19, 14), power=2.6, finish="matte"), stem="drop", length=21, finish="matte", dot="#e8622c")
pebble("jbl.tune-buds", "#e9e6e6", dict(size=(35, 19, 14), power=2.6, finish="matte"), shape="round", size=0.92, finish="matte", ring=STEEL, disc=0.7)
pebble("jbl.wave-buds-2", BLACK, dict(size=(33, 20, 14), power=4, finish="matte"), shape="round", size=0.9, finish="matte", face=("#3a3d43", "satin"), disc=0.72)
over("jbl.tune-780nc", "#b7a6d6", cup="oval", arm="broad", pad="#a897c8", finish="matte", band="slim", face=("#c6b7e2", "satin"), disc=0.7)

# QCY, Baseus
stem("qcy.ailybuds-pro", WHITE, dict(size=(30, 22, 12.5), power=2.6, finish="gloss"), stem="rod", length=22, finish="gloss", ring=SILVER)
over("qcy.h3-pro", "#d9d6cf", cup="oval", arm="yoke", armc=SILVER, arm_finish="metal", pad="#cbc7bf", finish="satin", band="slim")
stem("qcy.melobuds-n30", BLACK, dict(size=(28, 23, 13), power=3.2, finish="matte"), stem="flat", length=20, finish="matte")
stem("qcy.melobuds-n65", WHITE, dict(size=(28, 24, 13), power=2.8, finish="satin"), stem="drop", length=20, finish="satin", ring=STEEL)
stem("qcy.melobuds-n70", "#8f7fb8", dict(size=(32, 21, 13), power=2.3, finish="pearl"), stem="paddle", length=20, finish="pearl", face=("#b3a5d6", "metal"), half=True)
stem("qcy.melobuds-pro", "#2a2c31", dict(size=(27, 22, 13), power=2.6, finish="matte"), stem="flat", length=16, finish="satin", face=("#4b4f56", "metal"))
stem("qcy.t13-anc-2", "#25272c", dict(size=(29, 22, 14), power=2.4, finish="matte"), stem="rod", length=21, finish="matte", dot="#9aa0a8")
stem("qcy.t18", WHITE, dict(size=(28, 24, 13), power=2.4, finish="gloss"), stem="taper", length=21, finish="gloss")
clip("baseus.bass-bc1", "#e7b9bf", dict(size=(28, 22, 14), power=2.6, finish="satin"), back="bean", bridge=2.1, finish="satin")
clip("baseus.bowie-mc1", BLACK, dict(size=(29, 23, 14), power=2.8, finish="matte"), back="block", bridge=1.9, finish="satin", ring=GOLD)
stem("baseus.bass-bp1-pro", WHITE, dict(size=(28, 24, 13), power=2.6, finish="satin"), stem="flat", length=21, finish="satin", head="round", face=("#dcdfe3", "satin"))
stem("baseus.bass-bp1-ultra", BLACK, dict(size=(29, 23, 13), power=2.8, finish="satin"), stem="paddle", length=20, finish="satin", head="round", ring=GOLD)

# Nothing, CMF
CUBE = dict(form="box", size=(27, 27, 12), split=0.34, edge=3.4)
stem("nothing.cmf-buds", "#3b3d42", dict(size=(27.3, 27.3, 11.4), opening="book", dial="#9a9fa8", finish="matte"), head=((8.2, 6.2, 8.2), (-3.4, 1.8, 0.4)), neck=2, stem="bar", length=22, width=3.0, top=8.4, out=5.0, offset=4.0, finish="matte", slot=False, mark="#24262a", mark_at=(1.7, -10.0), dot="#85898f", mic=-14.6)
stem("nothing.cmf-buds-2", "#c5d8ad", dict(CUBE, finish="matte"), stem="paddle", disc="#dbe7ca", length=21, finish="gloss", face=("#b7cb9d", "matte"))
stem("nothing.cmf-buds-2-plus", "#39405f", dict(CUBE, finish="matte"), stem="paddle", disc="#6470a0", length=21, finish="gloss", face=("#4a527a", "matte"))
stem("nothing.cmf-buds-2a", "#e2622b", dict(CUBE, finish="matte"), stem="paddle", disc="#f0895c", length=20, finish="matte")
stem("nothing.cmf-buds-neo", "#3a3c40", dict(CUBE, size=(26, 26, 12), finish="matte"), stem="paddle", length=20, finish="gloss", face=("#4b4e53", "matte"))
stem("nothing.cmf-buds-pro", "#d5d5d1", dict(CUBE, finish="matte"), stem="paddle", length=22, finish="matte", tip="#e8e8e5")
stem("nothing.cmf-buds-pro-2", "#4f7fc0", dict(CUBE, finish="matte"), stem="paddle", disc="#8fb2e2", length=21, finish="matte", dot="#a9c4ea")
over("nothing.cmf-headphone-pro", "#cbd9b4", cup="round", arm="yoke", pad="#d8e3c6", finish="matte", face=("#b7c79c", "satin"), disc=0.5, band="wide")
neck("nothing.cmf-neckband-pro", "#e2622b", finish="matte", ring="#2a2c30", bud="#e2622b", cord="#e2622b")
CLEAR = dict(form="box", size=(27, 27, 12), clear="all", split=0.30)
stem("nothing.ear-1", WHITE, dict(CLEAR), stem="square", length=24, clear="#f4f4f2", finish="gloss")
stem("nothing.ear-2", BLACK, dict(CLEAR, size=(26, 26, 11.5), inner="#1d1f22", color=BLACK), stem="square", length=23, clear="#1b1c1f", inner="#2b2d31", finish="gloss")
stem("nothing.ear", WHITE, dict(CLEAR, size=(26, 26, 11), inner="#1f2023"), stem="square", length=23, clear="#1b1c1f", inner="#24262a", finish="gloss")
stem("nothing.ear-3", WHITE, dict(CLEAR, size=(27, 26, 11.5), band=SILVER, inner="#c9ccd0"), stem="square", length=23, clear="#c9ccd0", inner="#c3c7cc", finish="gloss", cap=SILVER)
stem("nothing.ear-a", "#f2cf38", dict(form="box", size=(31, 24, 12), clear=True, split=0.30, inner="#f2cf38", color="#f2cf38"), stem="square", length=23, clear="#f2cf38", inner="#ece8d8", finish="gloss", tip="#f7e7a0")
stem("nothing.ear-3a", "#efa9b6", dict(form="box", size=(31, 24, 13), power=3.2, clear=True, split=0.30, inner="#efa9b6", color="#efa9b6"), stem="square", length=22, clear="#1c1d20", inner="#232528", finish="gloss", tip="#f8dde2")
hook("nothing.ear-open", WHITE, dict(form="box", size=(40, 19, 9.5), clear=True, split=0.30), open=True, wire=1.2, ring=SILVER)
half_open("nothing.ear-stick", WHITE, dict(form="tube", size=(41, 14.5, 14.5), clear=True, opening="none"), stem="square", length=24, clear="#f4f4f2", finish="gloss")
over("nothing.headphone-1", "#e7e8e8", cup="square", arm="stick", armc=SILVER, arm_finish="metal", pad="#1f2124", finish="metal", window="#eceded", band="slim")
over("nothing.headphone-a", "#f0d04a", cup="square", arm="stick", armc="#e9e9e6", pad="#efefec", finish="satin", face=("#fbe27a", "gloss"), disc=0.62)

# OnePlus
stem("oneplus.buds-3", "#7ba0c8", dict(size=(29, 24, 12), finish="satin"), stem="flat", length=20, finish="satin", half=True, face=("#a9c4e2", "metal"))
stem("oneplus.buds-4", "#b5ccb6", dict(size=(30, 23, 12.5), finish="satin"), stem="blade", length=20, finish="satin", half=True, face=("#d4e3d3", "metal"))
stem("oneplus.buds-ace", BLACK, dict(size=(29, 23, 13), finish="matte"), stem="flat", length=19, finish="satin")
clip("oneplus.buds-clip", "#d8a8a2", dict(size=(28, 23, 13), power=2.6, finish="satin"), back="bean", bridge=1.9, finish="satin", ring="#e9cdc8")
stem("oneplus.buds-pro-2", "#54705b", dict(FLAT, finish="matte"), stem="blade", length=20, finish="matte", half=True, face=("#8aa88f", "metal"))
stem("oneplus.buds-pro-2r", "#24262a", dict(FLAT, finish="matte"), stem="blade", length=20, finish="matte", half=True, face=("#5b6067", "metal"))
stem("oneplus.buds-pro-3", "#d9cfbd", dict(FLAT, finish="leather"), stem="blade", length=20, finish="satin", half=True, face=("#efe7d7", "metal"))
stem("oneplus.buds-pro-4", "#5d6167", dict(size=(32, 21, 13), power=2.4, finish="matte", band=SILVER), stem="taper", length=19, finish="matte", ring=SILVER)
stem("oneplus.buds-z2", WHITE, dict(size=(33, 20, 14), power=2.6, finish="gloss"), stem="round", length=21, finish="gloss", dot=SILVER)
neck("oneplus.bullets-wireless-z3", "#b32a2f", finish="matte", ring=INK, cord="#b32a2f")
neck("oneplus.bulletswireless-z2-anc", "#2c3f36", finish="matte", ring=STEEL)
stem("oneplus.nord-buds-2", "#4a4e53", dict(size=(32, 21, 13), power=3.8, finish="matte"), stem="drop", length=20, finish="matte", dot="#b9bdc2")
stem("oneplus.nord-buds-2r", "#2e4d80", dict(TALL, size=(23, 26, 13), finish="matte"), stem="flat", length=20, finish="matte", dot="#7f9ccc")
stem("oneplus.nord-buds-3", "#9ea2a7", dict(EGG, finish="matte"), stem="drop", length=20, finish="matte", dot="#d5d8db")
stem("oneplus.nord-buds-3-pro", "#aecdb9", dict(size=(28, 24, 13), power=2.2, finish="satin"), stem="blade", length=20, finish="satin", face=("#d2e5d8", "metal"))
stem("oneplus.nord-buds-3r", "#93b3dc", dict(size=(28, 24, 14), power=2.8, finish="matte"), stem="drop", length=20, finish="matte", dot="#d6e3f5")
stem("oneplus.nord-buds-4", "#2f8488", dict(size=(29, 24, 13), power=2.6, finish="matte"), stem="drop", length=20, finish="satin", dot="#93cbcc")
stem("oneplus.nord-buds-4-pro", INK, dict(size=(31, 21, 13), power=4.2, finish="matte"), stem="blade", length=20, finish="matte")

# OPPO
stem("oppo.enco-air2-pro", "#e9eef0", dict(size=(29, 24, 13), power=2.4, clear=True, split=0.10, inner="#dfe6e8"), stem="rod", length=21, finish="gloss")
stem("oppo.enco-air3-pro", "#a9c9b3", dict(size=(29, 24, 13), power=2.4, clear=True, split=0.10, inner="#a9c9b3"), stem="flat", length=20, finish="gloss", tip="#e8f0ea")
half_open("oppo.enco-air3i", WHITE, dict(size=(29, 23, 13), power=2.4, clear=True, split=0.10), stem="round", length=22, width=3.1, finish="gloss")
stem("oppo.enco-air5", WHITE, dict(size=(28, 24, 13), power=2.4, finish="gloss"), stem="rod", length=20, finish="gloss")
stem("oppo.enco-air5-pro", BLACK, dict(size=(28, 24, 13), power=2.4, finish="matte"), stem="rod", length=20, finish="matte", ring="#54585e")
pebble("oppo.enco-buds", WHITE, dict(size=(33, 19, 15), power=2.4, finish="satin"), shape="oval", size=0.92, finish="gloss")
stem("oppo.enco-buds2", "#23262b", dict(TALL, size=(23, 26, 13), finish="matte"), stem="flat", length=20, finish="matte")
stem("oppo.enco-buds2-pro", "#e9e9e6", dict(size=(30, 22, 13), power=3.6, finish="matte"), stem="flat", length=21, finish="matte", dot="#b9bcc0")
stem("oppo.enco-buds3-pro", "#4b5057", dict(size=(29, 24, 13), power=3.2, finish="matte"), stem="flat", length=20, finish="matte", dot="#9aa0a8")
stem("oppo.enco-free2", "#a5bfe0", dict(size=(30, 23, 13), power=2.4, finish="gloss"), stem="flat", length=22, finish="gloss", tip="#e6edf7")
stem("oppo.enco-free3", "#a3bf9f", dict(size=(29, 24, 13), power=2.4, finish="satin"), stem="rod", length=20, finish="satin", ring="#d5e2d2")
stem("oppo.enco-x", INK, dict(size=(33, 24, 12), power=2.4, finish="gloss", band=SILVER), stem="flat", length=21, finish="gloss", ring=SILVER)
stem("oppo.enco-x4", "#b3a8d8", dict(size=(32, 22, 12.5), power=2.4, finish="pearl"), stem="flat", length=20, finish="pearl", ring=SILVER, tip="#ece8f5")

# realme
RM = dict(power=2.6)
stem("realme.buds-air-pro", "#24272c", dict(size=(29, 24, 13), power=2.3, finish="gloss"), stem="round", length=23, finish="gloss")
stem("realme.buds-air-3", "#4a6da6", dict(size=(29, 24, 13), power=2.3, finish="gloss"), stem="flat", length=21, finish="gloss", ring="#a9bfe0")
stem("realme.buds-air-3-neo", WHITE, dict(size=(28, 24, 13), power=2.4, clear=True, split=0.10), stem="round", length=22, finish="gloss", dot=SILVER)
stem("realme.buds-air-3s", "#efd23c", dict(size=(29, 24, 13), power=2.4, clear=True, split=0.12, inner="#efd23c"), stem="flat", length=20, finish="gloss", tip="#2a2b2e")
stem("realme.buds-air-5", "#34557e", dict(size=(29, 23, 13), power=2.8, finish="matte"), stem="flat", length=21, finish="gloss", face=("#5a7fae", "pearl"))
stem("realme.buds-air-5-pro", "#e6d2b4", dict(FLAT, finish="gloss"), stem="flat", length=22, finish="gloss", half=True, face=("#f3e5cf", "pearl"), tip="#f4ecdf")
stem("realme.buds-air6", "#5d7d68", dict(size=(28, 24, 13), power=2.3, finish="gloss"), stem="flat", length=21, finish="gloss", face=("#86a491", "pearl"))
stem("realme.buds-air6-pro", "#8fa6c6", dict(FLAT, finish="pearl"), stem="flat", length=21, finish="pearl", half=True, face=("#c0cfe3", "metal"))
stem("realme.buds-air7", "#b6a5dc", dict(size=(30, 23, 13), power=4, finish="matte", clear=True, split=0.30, inner="#b6a5dc", color="#b6a5dc"), stem="flat", length=20, finish="gloss", tip="#ebe6f6")
stem("realme.buds-air7-pro", "#b92d2f", dict(size=(31, 21, 12.5), power=4, finish="metal"), stem="square", length=20, finish="pearl", face=("#d9494b", "metal"))
stem("realme.buds-air8", "#cbb383", dict(size=(29, 23, 13), power=4, finish="matte"), stem="square", length=20, finish="gloss", face=("#e2cfa6", "matte"))
stem("realme.buds-air8-pro", INK, dict(size=(31, 21, 13), power=4.2, finish="matte", lid="#212327", lid_finish="gloss"), stem="square", length=20, finish="gloss", face=("#3a3d42", "matte"))
clip("realme.buds-clip", "#cdb68a", dict(size=(28, 23, 13), power=2.6, finish="pearl"), back="bean", bridge=2.0, finish="pearl", ring="#e6d7b6")
pebble("realme.buds-q2s", "#b9d8bb", dict(size=(31, 21, 15), power=2.3, clear=True, split=0.10, inner="#b9d8bb"), shape="round", size=0.88, finish="gloss", tip="#e8f2e8")
stem("realme.buds-t01", "#24272b", dict(size=(28, 23, 13.5), power=2.5, finish="matte"), stem="round", length=20, finish="satin")
stem("realme.buds-t100", "#dfe5ea", dict(size=(28, 24, 13.5), power=2.4, finish="gloss"), stem="flat", length=20, finish="gloss", dot="#8fa2b8")
stem("realme.buds-t110", "#6f9fd8", dict(size=(28, 24, 13.5), power=2.5, finish="satin", lid="#a9c7ea"), stem="flat", length=20, finish="satin")
stem("realme.buds-t200", "#a9c46a", dict(size=(29, 23, 13), power=3, finish="matte"), stem="flat", length=20, finish="satin", face=("#c5dc8d", "gloss"))
stem("realme.buds-t200x", "#a9c8e8", dict(size=(32, 24, 14), power=3, finish="matte"), stem="flat", length=20, finish="satin")
stem("realme.buds-t200-lite", "#212327", dict(size=(29, 24, 13.5), power=2.8, finish="matte", inside="#f6ab1e", rise=1.0, led="#5fdc4e", led_x=9, led_z=0.7), head=((9.0, 7.0, 8.8), (-2.2, 1.2, 0.8)), neck=4, stem="round", length=22, width=3.6, top=-1, out=3.4, lean=8, finish="matte", disc=("#5b5f66", "metal"), disc_at=(5.4, 0.8), slot=False, mic=-6.5, tip=BLACK)
stem("realme.buds-t300", "#5b7b67", dict(size=(29, 24, 13), power=2.2, finish="gloss"), stem="flat", length=21, finish="gloss", ring="#a9c2b2")
stem("realme.buds-t310", "#ab9bd2", dict(size=(29, 24, 13), power=2.8, finish="satin"), stem="flat", length=20, finish="satin", face=("#c9bde6", "pearl"))
stem("realme.buds-t500", WHITE, dict(form="box", size=(30, 20, 13), finish="matte"), stem="square", length=20, finish="satin", face=("#dfe1e4", "matte"))
stem("realme.buds-t500-pro", "#f0cf3f", dict(form="box", size=(31, 20, 13), finish="matte", inside=INK), stem="square", length=20, finish="matte", face=(INK, "gloss"), tip=BLACK)
neck("realme.buds-wireless-3", "#eacb36", finish="matte", ring=INK, cord="#25272a", bud="#25272a")
neck("realme.buds-wireless-5-anc", "#7a69a8", finish="satin", ring=SILVER)

# Samsung
GB = dict(form="box", size=(25, 25, 14), power=3.4, edge=6)
pebble("samsung.galaxy-buds", "#f1e06a", dict(size=(35, 19, 13.5), power=2.4, finish="satin"), shape="bean", size=0.86, finish="pearl", wing="#e3d25d", tip="#f8f2c4")
pebble("samsung.galaxy-buds-plus", "#a3c1e4", dict(size=(35, 19, 13.5), power=2.4, finish="gloss"), shape="bean", size=0.86, finish="pearl", wing="#93b2d6", tip="#e3edf8")
add("samsung.galaxy-buds-live", "live", "#b0745a", dict(GB, finish="gloss"))
pebble("samsung.galaxy-buds-pro", "#a892cc", dict(GB, finish="matte"), shape="oval", size=0.9, finish="gloss", tip="#d5cbe6", face=("#bdaade", "gloss"), disc=0.8)
pebble("samsung.galaxy-buds2", "#59604a", dict(GB, color="#efefec", finish="gloss", inside="#59604a"), shape="round", size=0.88, finish="gloss", tip="#aeb49c")
pebble("samsung.galaxy-buds2-pro", "#c0b0de", dict(GB, finish="matte"), shape="oval", size=0.84, finish="matte", tip="#e6def3")
pebble("samsung.galaxy-buds-fe", WHITE, dict(GB, finish="gloss"), shape="oval", size=0.88, finish="gloss", wing="#e6e6e2")
pebble("samsung.galaxy-buds-core", BLACK, dict(GB, finish="matte"), shape="oval", size=0.86, finish="matte", wing="#26282b")
BLADE = dict(size=(25, 24, 13), form="box", power=3.6, edge=5, clear=True, split=0.10)
half_open("samsung.galaxy-buds3", "#c3c6ca", dict(BLADE, inner="#c3c6ca", color="#c3c6ca"), stem="prism", length=23, width=3.2, finish="pearl", face=("#dfe1e4", "metal"))
stem("samsung.galaxy-buds3-pro", "#b3b7bc", dict(BLADE, inner="#b3b7bc", color="#b3b7bc"), stem="prism", length=23, width=3.2, finish="pearl", face=("#d5d8dc", "metal"), dot="#d9f0ff")
stem("samsung.galaxy-buds3-fe", "#5c6066", dict(BLADE, inner="#5c6066", color="#5c6066"), stem="prism", length=22, width=3.2, finish="satin")
half_open("samsung.galaxy-buds4", BLACK, dict(BLADE, size=(29, 21, 13), inner="#25272b", color=BLACK), stem="blade", length=22, width=3.2, finish="satin", face=("#5a5e64", "metal"))
stem("samsung.galaxy-buds4-pro", "#f0efeb", dict(BLADE, size=(29, 21, 13)), stem="blade", length=22, width=3.2, finish="satin", face=("#d9dbde", "metal"))

# Sennheiser
over("sennheiser.accentum", "#ecebe7", cup="oval", arm="stick", armc="#dcdad4", pad="#dcdad4", finish="matte", band="slim")
over("sennheiser.accentum-plus", BLACK, cup="oval", arm="stick", finish="matte", band="slim", ring=GRAPHITE)
pebble("sennheiser.accentum-true-wireless", BLACK, dict(size=(33, 22, 15), power=4, finish="matte"), shape="round", size=0.95, finish="matte", face=("#2a2c30", "gloss"), disc=0.7)
over("sennheiser.hdb-630", "#232529", cup="oval", arm="stick", armc=SILVER, arm_finish="metal", finish="satin", face=("#3a3d42", "metal"), disc=0.6)
over("sennheiser.momentum-4", "#dfdcd5", cup="oval", arm="stick", armc="#8f9196", pad="#d3cfc6", finish="matte", band="slim", bandc="#8d8f93")
over("sennheiser.momentum-5", "#40557a", cup="round", arm="yoke", armc=SILVER, arm_finish="metal", pad="#37496a", finish="matte", band="slim", face=("#4d6590", "matte"), disc=0.8)
pebble("sennheiser.momentum-true-wireless-3", "#3d4045", dict(size=(36, 23, 17), power=5, finish="leather"), shape="square", size=0.98, finish="satin", face=("#5a5e65", "metal"), disc=0.62)
pebble("sennheiser.momentum-true-wireless-4", "#23252a", dict(size=(36, 23, 17), power=5, finish="fabric"), shape="square", size=0.98, finish="satin", face=(COPPER, "metal"), disc=0.62, ring="#8f6447")

# Sony
XM = dict(size=(31, 21, 14), power=3.2, finish="matte")
add("sony.linkbuds", "loop", "#54585d", dict(size=(24, 20, 14), power=3, finish="matte"))
pebble("sony.linkbuds-s", "#e4dac8", dict(size=(30, 21, 14), power=2.6, finish="matte"), shape="round", size=0.86, finish="matte", tip="#efe9dd")
pebble("sony.linkbuds-fit", "#7c927f", dict(size=(29, 21, 14), power=3, finish="matte"), shape="round", size=0.84, finish="matte", wing="#8da390", tip="#c9d3c9")
pebble("sony.wf-1000xm3", "#232427", dict(size=(38, 22, 15), power=3.4, finish="matte", lid=COPPER, lid_finish="metal", split=0.55), shape="oval", size=1.08, lean=-28, finish="matte", mic=COPPER, face=("#2d2f33", "gloss"), disc=0.62)
pebble("sony.wf-1000xm4", "#d6cfc3", dict(size=(31, 20, 15), power=3.2, finish="matte"), shape="round", size=1.02, finish="matte", mic=COPPER, tip="#e9e4db")
pebble("sony.wf-1000xm5", "#d8b5ab", dict(size=(32, 20, 13), power=2.6, finish="matte"), shape="round", size=0.88, finish="gloss", mic="#e8c9bd", tip="#efdcd6")
pebble("sony.wf-1000xm6", "#b9bbbd", dict(size=(29, 24, 13), power=4.2, finish="matte"), shape="square", size=0.9, finish="matte", mic=SILVER, tip="#e2e3e4")
pebble("sony.wf-c500", "#e5835f", dict(size=(39, 17, 15), power=3, finish="matte", clear=True, split=0.10, inner="#e5835f"), shape="round", size=0.88, finish="matte", tip="#f3d5c9")
pebble("sony.wf-c510", "#8fb1d6", dict(size=(36, 17, 14), power=3, finish="matte"), shape="round", size=0.82, finish="matte", tip="#dbe7f3")
pebble("sony.wf-c700n", "#a6b5a1", dict(size=(37, 19, 15), power=3, finish="matte"), shape="round", size=0.88, finish="matte", tip="#dfe5dc")
pebble("sony.wf-c710n", "#6f97c9", dict(size=(35, 20, 14), power=3, finish="satin"), shape="round", size=0.88, finish="gloss", face=("#c5d9f0", "clear"), disc=0.75, tip="#dbe6f4")
pebble("sony.wf-sp800n", "#35507a", dict(size=(38, 24, 16), power=3, finish="matte"), shape="oval", size=1.06, finish="matte", wing="#2d4468", face=("#456493", "satin"), disc=0.6)
over("sony.mdr-xb950bt", "#a32430", cup="round", arm="broad", armc="#2a2b2e", pad="#1d1e20", finish="pearl", ring="#c9434f", band="wide")
over("sony.ult-wear", "#566158", cup="oval", arm="broad", pad="#4b554d", finish="matte", band="slim", face=("#647066", "satin"), disc=0.7)
over("sony.wh-1000xm2", "#c6b59b", cup="oval", arm="broad", pad="#b7a68c", finish="leather", ring="#dccdb4")
over("sony.wh-1000xm3", "#202124", cup="oval", arm="broad", finish="matte", ring=COPPER)
over("sony.wh-1000xm4", "#d9d2c7", cup="oval", arm="broad", pad="#cdc5b8", finish="matte", ring="#c89a78")
over("sony.wh-1000xm5", "#dcd8d0", cup="oval", arm="stick", armc="#cfcac1", pad="#d0cbc1", finish="matte", band="slim")
over("sony.wh-1000xm6", "#2f3c55", cup="oval", arm="stick", armc="#3b4a67", pad="#29354b", finish="matte", band="frame")
over("sony.wh-ch520", "#e9d9a8", cup="small", arm="broad", pad="#e0cf9c", finish="matte", band="slim", deep=14)
over("sony.wh-ch720n", "#4d72a8", cup="oval", arm="broad", pad="#43659a", finish="matte", band="slim")
over("sony.wh-xb900n", "#2c4166", cup="oval", arm="broad", pad="#263859", finish="matte", band="wide")
over("sony.wh-xb910n", "#6d7278", cup="oval", arm="broad", pad="#5d6167", finish="matte", band="wide", face=("#7f848a", "satin"), disc=0.7)
neck("sony.wi-c100", "#4f79ad", slim=True, finish="matte", ring="#7d9fca")
neck("sony.wi-sp600n", BLACK, slim=True, finish="matte", ring=STEEL)

# Soundcore
pebble("soundcore.a20i", WHITE, dict(size=(30, 19, 14), power=2.4, finish="gloss"), shape="round", size=0.82, finish="gloss")
clip("soundcore.aeroclip", "#a87f70", dict(size=(28, 24, 13), power=2.6, finish="pearl"), back="ball", bridge=1.7, finish="pearl", ring="#d9b9a9")
clip("soundcore.c30i", BLACK, dict(size=(28, 23, 13), power=3, finish="matte"), back="block", bridge=2.3, finish="matte")
clip("soundcore.c50i", "#a594cf", dict(size=(28, 23, 13), power=2.6, finish="satin"), back="bean", bridge=2.0, finish="satin")
pebble("soundcore.liberty-2-pro", "#202226", dict(SLIDE, size=(33, 21, 14), finish="matte"), shape="oval", size=1.05, finish="matte", face=("#3a3d42", "metal"), disc=0.72, wing="#1f2124")
pebble("soundcore.liberty-2-pro-plus", "#1d1f22", dict(SLIDE, size=(33, 21, 14), finish="matte"), shape="oval", size=1.05, finish="matte", face=("#7a6142", "metal"), disc=0.72, wing="#1f2124")
pebble("soundcore.liberty-3-pro", "#6d6085", dict(SLIDE, size=(31, 22, 14), finish="pearl"), shape="oval", size=0.94, finish="pearl", wing="#5f5376", face=("#8f80ab", "metal"), disc=0.7)
stem("soundcore.liberty-4", WHITE, dict(SLIDE, finish="gloss"), stem="drop", length=21, finish="gloss", face=("#dfe2e6", "pearl"))
stem("soundcore.liberty-4-nc", "#4a7fc2", dict(size=(30, 23, 13), power=2.8, finish="satin"), stem="flat", length=21, finish="satin", tip="#d3e0f1")
stem("soundcore.liberty-4-pro", "#a9c5e0", dict(SLIDE, size=(29, 26, 13), screen=True, finish="gloss"), stem="drop", length=21, finish="gloss", face=("#d0e0f0", "pearl"), tip="#e8f0f8")
stem("soundcore.liberty-5", "#f0bfa9", dict(SLIDE, size=(28, 26, 13), finish="matte"), stem="drop", length=20, finish="matte", tip="#f9e7df")
stem("soundcore.liberty-air-2-pro", "#33517f", dict(SLIDE, size=(30, 23, 13), finish="matte"), stem="flat", length=22, finish="satin", ring=SILVER)
stem("soundcore.life-a2-nc", BLACK, dict(size=(32, 21, 14), power=2.8, finish="matte"), stem="flat", length=21, finish="satin", ring=GRAPHITE)
pebble("soundcore.life-dot-2-nc", "#212327", dict(size=(33, 20, 15), power=2.6, finish="matte"), shape="round", size=0.95, finish="matte", face=("#33363b", "gloss"), disc=0.75)
pebble("soundcore.life-dot-2s", BLACK, dict(size=(32, 20, 15), power=3.2, finish="matte"), shape="round", size=0.92, finish="matte", wing="#232528", ring=STEEL, disc=0.6)
stem("soundcore.life-note-3", INK, dict(size=(32, 21, 14), power=2.6, finish="gloss"), stem="round", length=22, finish="gloss", ring=STEEL)
stem("soundcore.life-note-3s", WHITE, dict(size=(30, 22, 13), power=2.6, finish="gloss"), stem="round", length=22, finish="gloss", ring=STEEL)
stem("soundcore.life-p2-mini", "#23262a", dict(size=(27, 21, 14), power=2.4, finish="matte"), stem="round", length=19, width=3.3, finish="matte", dot="#d84a3a")
stem("soundcore.life-p3", "#d95a4c", dict(size=(31, 22, 14), power=2.6, finish="satin"), stem="flat", length=22, finish="satin", tip="#f4d9d5")
over("soundcore.life-2-neo", BLACK, cup="oval", arm="broad", finish="matte", ring="#8d2f35")
over("soundcore.life-q30", "#1d1f22", cup="oval", arm="broad", finish="matte", face=("#33363b", "satin"), disc=0.7)
over("soundcore.life-q35", "#26385a", cup="oval", arm="broad", finish="satin", pad="#22314e", ring=GOLD)
over("soundcore.life-tune", "#232529", cup="oval", arm="broad", finish="matte", band="wide")
over("soundcore.life-tune-pro", "#202226", cup="oval", arm="broad", finish="satin", band="wide", ring=STEEL)
stem("soundcore.p20i", "#e8e9ea", dict(size=(27, 24, 13), power=2.6, finish="matte"), stem="round", length=20, finish="satin")
stem("soundcore.p25i", "#22252a", dict(size=(27, 24, 13), power=2.6, finish="matte"), stem="round", length=20, finish="satin", face=("#373b41", "gloss"))
stem("soundcore.p30i", "#86a98f", dict(size=(33, 21, 13), power=4, finish="matte"), stem="flat", length=20, finish="matte", tip="#d8e4da")
stem("soundcore.p31i", "#9dc0e6", dict(size=(29, 23, 13), power=3.2, finish="matte"), stem="flat", length=20, finish="satin", tip="#e3edf8")
stem("soundcore.p40i", "#9a86cf", dict(size=(33, 22, 13), power=4, finish="matte"), stem="blade", length=20, finish="matte", tip="#e3dcf3")
over("soundcore.q11i", "#2a2c30", cup="smalloval", arm="yoke", finish="matte")
over("soundcore.q20i", "#4f6d9c", cup="oval", arm="broad", finish="matte", pad="#46618c")
stem("soundcore.r50i", "#b9d9c8", dict(size=(27, 24, 13.5), power=2.4, finish="matte"), stem="round", length=20, finish="satin", tip="#e9f3ee")
stem("soundcore.r50i-nc", "#5b6067", dict(size=(28, 24, 13.5), power=2.6, finish="matte"), stem="flat", length=20, finish="satin")
stem("soundcore.r60i-nc", WHITE, dict(size=(29, 23, 13), power=3.2, finish="matte"), stem="flat", length=20, finish="satin", dot="#a9adb3")
pebble("soundcore.sleep-a30", "#e7e9e4", dict(SLIDE, size=(29, 24, 14), finish="matte"), shape="oval", size=0.72, finish="matte", wing="#d9dcd5")
over("soundcore.space-2", "#a9c7b7", cup="oval", arm="broad", pad="#9ebcac", finish="matte", band="slim")
pebble("soundcore.space-a40", "#31415f", dict(size=(30, 21, 14), power=2.4, finish="matte"), shape="round", size=0.86, finish="satin", face=("#46597f", "metal"), disc=0.7)
over("soundcore.space-one", "#a6bfdc", cup="oval", arm="broad", pad="#9ab4d2", finish="matte", band="slim")
over("soundcore.space-one-pro", "#e6dccb", cup="oval", arm="stick", armc=GOLD, arm_finish="metal", pad="#dcd1bf", finish="satin", band="slim")
over("soundcore.space-q45", "#2f3f5c", cup="oval", arm="broad", pad="#29374f", finish="satin", ring=SILVER)
hook("soundcore.sport-x20", BLACK, dict(size=(36, 23, 17), power=3.4, finish="matte"), finish="matte", face=("#33363b", "gloss"), wire=1.5, pod=2.3)
hook("soundcore.v20i", "#e9e8ee", dict(size=(34, 22, 15), power=2.6, finish="matte"), open=True, finish="satin", wire=1.4)
over("soundcore.vortex", "#1f2125", cup="oval", arm="yoke", finish="satin", ring=STEEL)

# SOUNDPEATS, TRUEFREE, Technics
stem("soundpeats.air4-pro", BLACK, dict(size=(30, 23, 13), power=2.4, finish="gloss"), stem="rod", length=22, finish="gloss", ring=COPPER)
half_open("soundpeats.air5", INK, dict(size=(28, 24, 13), power=2.4, finish="gloss"), stem="flat", length=23, width=3.1, finish="gloss", face=("#33363b", "gloss"))
stem("soundpeats.air5-pro-plus", "#1f2023", dict(size=(30, 23, 13), power=2.4, finish="gloss", band=GOLD), stem="flat", length=22, finish="gloss", face=(GOLD, "metal"))
stem("soundpeats.aura-nebula", "#4a4668", dict(size=(31, 22, 12.5), power=3.6, finish="metal", lid="#6a6494"), stem="blade", length=20, finish="pearl", face=("#8d86bd", "metal"))
stem("soundpeats.c30", "#ecc94b", dict(size=(29, 23, 13.5), power=2.8, finish="satin"), stem="flat", length=20, finish="satin", tip="#2a2b2e")
clip("soundpeats.clip1", "#8a8d92", dict(form="box", size=(28, 24, 14), finish="matte"), back="bean", bridge=1.6, finish="satin", ring=SILVER)
pebble("soundpeats.h3", "#3b3230", dict(size=(32, 21, 14), power=3, clear=True, split=0.10, inner="#26221f"), shape="bean", size=0.98, finish="gloss", face=(GOLD, "metal"), disc=0.62)
clip("soundpeats.pop-clip2", BLACK, dict(size=(28, 23, 14), power=2.4, finish="gloss"), back="ball", bridge=1.8, finish="gloss")
pebble("soundpeats.t3-pro", "#25272b", dict(size=(33, 20, 14.5), power=2.5, finish="matte"), shape="oval", size=0.94, finish="satin", ring=COPPER, disc=0.66)
clip("soundpeats.truefree-clip-c10", "#e9e6df", dict(size=(28, 23, 14), power=2.6, finish="satin"), back="bar", bridge=1.9, finish="satin")
pebble("technics.eah-az100", "#b9b7b1", dict(size=(34, 19, 14), power=3.4, finish="satin"), shape="round", size=0.92, finish="satin", face=("#dcdad4", "metal"), disc=0.8, tip="#e4e3df")


# Audionic, Zero Lifestyle, Microsoft
stem("audionic.paradox-e", "#d9812e", dict(size=(31, 24, 14.5), power=3.0, color="#1c1b1a", finish="satin", inside="#d9812e", lip="#d9812e", ribs=True, hump=(-10, 13, 4.5), led="#dff1ff", led_x=-10, led_z=0.10), head=((8.6, 6.6, 8.8), (-3.0, 1.4, 0.4)), neck=3, stem="paddle", length=22, width=3.6, top=6, out=4.2, lean=8, finish="satin", ribs=0.16, slot=False, light="#e9f4ff", tip="#17181a")
stem("zero-lifestyle.nebula", "#1d3b57", dict(size=(28.5, 27, 14.5), power=2.6, split=0.40, finish="leather", band=SILVER, led_z=0.55), head=((8.0, 6.2, 8.0), (-3.0, 1.4, -0.4)), neck=2, stem="round", length=23, width=3.4, top=5, out=3.2, lean=5, finish="satin", slot=False, cap=SILVER, tip="#22344e")
stem("zero-lifestyle.quantum-zbuds", "#17181b", dict(form="box", size=(30.5, 24, 12.5), power=5, edge=6, split=0.58, jaw=0.3, bib=0.74, lid_in=0.88, led=None, finish="gloss"), head=((8.2, 6.4, 7.0), (-3.2, 1.6, 0.6)), neck=2.5, stem="facet", length=24, width=4.1, top=8.5, out=4.4, lean=8, offset=3.4, finish="gloss", slot=False, mark="#b9bdc2", mark_at=(2.1, 1.6), mic=-10.5, aside=-0.9)
over("microsoft.modern-wireless-headset", "#2b2c2f", cup="small", arm="stick", armc="#3a3c40", band="frame", cushion=0.84, deep=15, cups=-38, finish="matte", boom="#2f3134")

# Pictures only: popular models that Samaat has no driver for. Their files in devices/ say so, and list no features.
half_open("apple.airpods", "#f6f6f4", dict(size=(27, 23, 11), power=3.4, finish="gloss"), stem="round", head="round", neck=3.5, length=21, width=2.7, finish="gloss", cap=STEEL)
stem("apple.airpods-pro", "#f6f6f4", dict(size=(30, 22.5, 11), power=3.4, finish="gloss"), stem="round", head="round", neck=3.5, length=17, width=2.8, finish="gloss", tip="#ededeb", cap=STEEL)
over("apple.airpods-max", "#5d6167", cup="tall", arm="stick", armc=STEEL, arm_finish="metal", bandc=STEEL, band_finish="metal", pad="#4a4d52", finish="metal", band="slim", round=12)
pebble("google.pixel-buds-a", "#f2f1ee", dict(size=(24, 31.5, 12.5), power=2.7, split=0.45, finish="matte"), shape="round", size=0.86, finish="matte", tip="#dfe2df", face=("#f7f6f3", "satin"), disc=0.86, wing="#dfe2df")
pebble("google.pixel-buds-pro", "#4a4c50", dict(size=(25, 31.6, 12.5), power=2.7, split=0.45, color="#f0efec", inside="#d9d9d6", finish="matte"), shape="round", size=0.96, finish="matte", face=("#55575b", "matte"), disc=0.86)
pebble("google.pixel-buds-pro-2", "#8d9286", dict(size=(25, 31.6, 12.5), power=2.7, split=0.45, color="#f0efec", inside="#d9d9d6", finish="matte"), shape="round", size=0.86, finish="matte", face=("#9a9f92", "matte"), disc=0.84, tip="#80857a")
pebble("google.pixel-buds-2a", "#aab4d4", dict(size=(24, 28.5, 12.5), power=2.7, split=0.45, color="#f0efec", inside="#d9d9d6", finish="matte"), shape="round", size=0.84, finish="matte", face=("#b9c2de", "matte"), disc=0.84, tip="#9ca7c9", wing="#9ca7c9")
pebble("beats.studio-buds-plus", "#1d1e21", dict(size=(36, 25, 12.7), power=2.5, finish="matte"), shape="bean", size=0.82, finish="satin", ring=GOLD, disc=0.5)
over("beats.solo-4", "#1f2023", cup="smalloval", arm="broad", finish="matte", band="slim", deep=15)
over("beats.studio-pro", "#202124", cup="oval", arm="broad", finish="matte", band="slim", round=11)
stem("xiaomi.redmi-buds-6-pro", "#b3a2d6", dict(size=(31, 24, 12.5), power=2.4, finish="satin"), stem="flat", length=17, width=3.6, finish="satin", face=("#c7b9e4", "gloss"))
half_open("xiaomi.redmi-buds-6-active", BLACK, dict(form="box", size=(24.5, 24, 11.5), power=3.4, edge=6, finish="matte"), stem="flat", length=19, width=3.3, finish="gloss")
half_open("xiaomi.buds-5", "#8c8f94", dict(form="tall", size=(24, 28, 12), power=2.8, split=0.10, finish="satin", lid_finish="gloss"), stem="taper", length=20, width=3.4, finish="matte", face=("#a7aab0", "gloss"))
stem("xiaomi.buds-5-pro", "#8f9298", dict(form="tall", size=(24.2, 30.2, 13.4), power=2.8, split=0.10, finish="satin", lid_finish="gloss"), stem="taper", length=19, width=3.6, finish="satin", face=("#b4b8be", "metal"))
over("jbl.tune-720bt", BLACK, cup="oval", arm="broad", finish="matte", band="slim")
over("jbl.tune-770nc", "#b9a9d8", cup="oval", arm="broad", pad="#ac9bcd", finish="matte", band="slim", face=("#c6b8e1", "satin"), disc=0.72)
stem("jbl.tour-pro-3", BLACK, dict(size=(34, 24, 14.5), power=3.6, screen=True, finish="satin"), stem="blade", length=19, width=3.8, finish="matte", face=("#3b3e44", "metal"))
stem("jbl.live-beam-3", "#8f86bd", dict(size=(33, 24, 13.5), power=3.4, screen=True, finish="satin"), stem="blade", length=19, width=3.6, finish="satin", face=("#a9a1d1", "metal"))
over("jbl.tour-one-m3", BLACK, cup="oval", arm="broad", armc="#3c3f44", arm_finish="metal", finish="satin", band="slim")
pebble("jabra.elite-10", "#e4d9c6", dict(size=(33, 24, 12.5), power=2.8, finish="matte"), shape="oval", size=0.94, finish="matte", tip="#d8ccb7", face=("#ebe2d2", "satin"), disc=0.62)
pebble("jabra.elite-8-active", "#2b3a57", dict(size=(33, 23, 12.5), power=2.8, finish="matte"), shape="round", size=0.9, finish="matte", face=("#36486b", "satin"), disc=0.62)
over("marshall.major-v", BLACK, cup="square", arm="stick", armc=GOLD, arm_finish="metal", finish="leather", band="slim", deep=14, round=5)
stem("marshall.motif-ii", BLACK, dict(form="box", size=(33, 22, 13), power=4.6, finish="leather"), stem="round", length=20, width=3.2, finish="matte", cap=GOLD)
over("bowers-wilkins.px7-s3", "#33363b", cup="oval", arm="stick", armc="#4a4e54", arm_finish="metal", finish="matte", band="slim", face=("#3e4247", "metal"), disc=0.66)
over("bowers-wilkins.px8-s2", "#1c1d20", cup="oval", arm="stick", armc=STEEL, arm_finish="metal", finish="leather", band="slim", face=("#34373c", "metal"), disc=0.66, ring=STEEL)
pebble("bowers-wilkins.pi8", "#2b2d31", dict(size=(32, 25, 14), power=2.6, finish="matte"), shape="round", size=0.94, finish="matte", face=("#6b6f75", "metal"), disc=0.6, ring=STEEL)
stem("motorola.moto-buds-plus", "#8b8e87", dict(size=(32, 22, 13.5), power=3.0, finish="matte"), stem="paddle", length=20, finish="pearl", face=("#a5a89f", "metal"))
over("audio-technica.ath-m50xbt2", BLACK, cup="oval", arm="yoke", ring=STEEL, finish="matte", band="wide")
pebble("tozo.t6", BLACK, dict(size=(29, 22, 14), power=3.2, finish="matte"), shape="round", size=0.88, finish="gloss", face=("#2c2e33", "gloss"), disc=0.7)
stem("boat.airdopes-141", BLACK, dict(form="tall", size=(23, 27, 13), finish="matte"), stem="flat", length=20, finish="matte")
stem("noise.buds-vs104", BLACK, dict(size=(28, 23, 13), power=2.6, finish="matte"), stem="flat", length=21, finish="satin")
hook("soundcore.aerofit-2", BLACK, dict(size=(36, 22, 14), power=2.8, finish="matte"), open=True, wire=1.4, face=("#33363b", "satin"), disc=4.2)
hook("shokz.openfit-2", BLACK, dict(form="box", size=(46, 24, 12), power=3.6, edge=7, finish="matte"), open=True, wire=1.2, face=("#2f3237", "satin"), disc=4.0)
add("shokz.openrun-pro-2", "bone", BLACK, finish="matte")


half_open("apple.airpods-4", "#f6f6f4", dict(size=(25, 23, 10.6), power=3.4, finish="gloss"), stem="round", head="round", neck=3.5, length=18, width=2.7, finish="gloss", cap=STEEL)
half_open("apple.airpods-5", "#f6f6f4", dict(size=(25, 23, 10.6), power=3.4, finish="gloss"), stem="round", head="round", neck=3.5, length=17.5, width=2.7, finish="gloss", cap=STEEL)
pebble("beats.studio-buds", "#c22a2f", dict(size=(36, 25, 12.7), power=2.5, finish="matte"), shape="bean", size=0.82, finish="satin", disc=0.5)
pebble("beats.fit-pro", "#a89fb8", dict(size=(31, 31, 14), power=2.6, finish="matte"), shape="bean", size=0.86, finish="satin", disc=0.5, wing="#9f96b0")
hook("beats.powerbeats-pro-2", BLACK, dict(form="box", size=(37.5, 33, 17), power=3.4, edge=9, finish="matte"), wire=1.5, finish="matte", face=("#2f3237", "satin"), disc=4.4)
pebble("beats.solo-buds", "#c5262c", dict(size=(27, 17, 12), power=2.8, clear="all", split=0.36, inner="#8d1a20", color="#c5262c"), shape="bean", size=0.8, finish="satin", disc=0.5)
stem("xiaomi.redmi-buds-5-pro", "#b9aad8", dict(size=(30.5, 23.4, 12.5), power=2.5, finish="leather"), stem="flat", length=18, width=3.5, finish="satin", face=("#cbbfe6", "pearl"))
stem("xiaomi.redmi-buds-6", "#a9cfc0", dict(size=(30.5, 25.8, 12.4), power=2.5, finish="matte"), stem="flat", length=18, width=3.5, finish="satin")
stem("xiaomi.buds-4-pro", "#222327", dict(size=(29.6, 23.3, 13.4), power=2.5, finish="matte", lid="#3a3c41", lid_finish="metal"), stem="flat", length=18, width=3.6, finish="matte", face=("#6d7077", "metal"))
pebble("jabra.elite-4", "#4b4e54", dict(size=(32, 19, 14), power=2.7, finish="matte"), shape="square", size=0.86, finish="matte", face=("#565a61", "satin"), disc=0.66)
pebble("jabra.elite-4-active", "#2c3b57", dict(size=(32, 21, 14), power=2.7, finish="matte"), shape="square", size=0.86, finish="matte", face=("#364868", "satin"), disc=0.66)
over("jbl.tune-520bt", BLACK, cup="round", arm="broad", finish="matte", band="slim", deep=14, round=0)
over("jbl.live-670nc", BLACK, cup="smalloval", arm="broad", finish="matte", band="slim", deep=15, face=("#2c2e33", "satin"), disc=0.72)
over("edifier.w820nb-plus", "#8c8f95", cup="oval", arm="broad", finish="matte")
over("edifier.w830nb", "#d9d1c2", cup="oval", arm="broad", finish="matte", ring=STEEL)
over("marshall.monitor-iii-anc", BLACK, cup="square", arm="stick", armc="#2b2d31", finish="leather", deep=17, round=8, ring=GOLD)
over("haylou.s35-anc", BLACK, cup="oval", arm="broad", armc=STEEL, arm_finish="metal", finish="matte", band="slim")
stem("bang-olufsen.beoplay-ex", "#2e3136", dict(size=(35, 21, 13), power=3.4, finish="metal"), stem="paddle", length=19, finish="matte", face=("#15161a", "gloss"), cap=STEEL)
pebble("bowers-wilkins.pi6", "#5a5e64", dict(size=(32, 25, 14), power=2.6, finish="matte"), shape="round", size=0.94, finish="matte", face=("#6a6e75", "satin"), disc=0.6)
pebble("technics.eah-az80", "#26272b", dict(size=(34, 20, 14.5), power=3.2, finish="matte", lid="#33353a", lid_finish="metal"), shape="round", size=0.92, finish="gloss", face=("#4a4d53", "metal"), disc=0.78)
clip("shokz.opendots-one", BLACK, dict(size=(29, 23, 13), power=2.8, finish="matte"), back="ball", ball=5.6, bridge=1.5, finish="matte", arm="#2c2e32", arm_finish="matte")

# ---- Colours -------------------------------------------------------------------------------------------------------
# What a model is sold in, by the maker's own names, from its page, its press release or a review (the sources are in
# docs/decisions/2026-12-30-earbud-pictures.md). The first is the one drawn above. How a colour looks is our reading of
# its name and of the reviews, so it is close, not exact. A model whose colours nobody looked up has no line here.
# A colour is its body colour, or that and changes to the line above: (colour, dict(case=..., face=...)).
COLOURS = {}


def colours(id, **names):
    COLOURS[id] = [(n.replace("_", " "), v if isinstance(v, tuple) else (v, {})) for n, v in names.items()]


K, W = "#222327", "#f1f1ee"  # black and white
same = None  # the colour the model is drawn in above

# Audio-Technica, Apple, Beats, boAt, Bose, Bowers & Wilkins
colours("audio-technica.ath-m50xbt2", Black=same, Deep_Sea="#23415c", Ice_Blue="#9dc0d6")
colours("apple.airpods-max", Space_Gray=same, Silver="#d9dadb", Sky_Blue="#9db9d0", Green="#b2c8b6", Pink="#d98d84", Midnight="#2a3140", Starlight="#e2dccf", Blue="#8fa6be", Purple="#b9aecb", Orange="#d98a5f")
colours("beats.studio-buds-plus", **{"Black & Gold": same}, Ivory=("#e9e3d5", dict(ring="#d9d2c2")), Cosmic_Silver="#a7aaae", Cosmic_Pink="#d9a7a4")
colours("beats.solo-4", Matte_Black=same, Slate_Blue="#4a5b74", Cloud_Pink="#e6c5c1")
colours("beats.studio-pro", Black=same, Navy="#2b3650", Sandstone="#d3c4ae", Deep_Brown="#54392f")
colours("boat.nirvana-lucid", Gunmetal_Black=same, Zinc_White="#dcdedd")
colours("boat.airdopes-141", Black=same, Cyan_Cider="#69b7bd", Thunder_Blue="#33507f", White_Purity=W, Olive_Green="#5d644a", Matte_Charcoal="#45484d", Cyber_Mint="#a7d6c1", Lavender_Bloom="#b7a8d6")
colours("bose.qc-ultra-earbuds-2", Deep_Plum=same, Black=K, White_Smoke="#e6e4de")
colours("bose.qc-ultra-headphones-2", Midnight_Violet=same, Black=K, White_Smoke="#e9e7e1", Driftwood_Sand="#cdbba3")
colours("bose.qc-headphones", Black=same, White_Smoke="#e9e7e1", Cypress_Green="#56665a", Blue_Dusk="#5b7391", Chilled_Lilac="#c5b9d8", Sandstone="#cdbba3", Petal_Pink="#e2b9bd", Moonlit_Grey="#8c9096")
colours("bose.qc-headphones-2", Eucalyptus_Green=same, Black=K, White_Smoke="#e9e7e1", Dewdrop_Mint="#bfdccd", Rosewood_Mauve="#a97c80")
colours("bowers-wilkins.px7-s3", Anthracite_Black=same, Canvas_White="#e8e5de", Indigo_Blue="#35456a", Frost_Blue="#b4c6d4", Vintage_Maroon="#5d2a31")
colours("bowers-wilkins.px8-s2", Onyx_Black=same, Warm_Stone="#d6ccbd", Midnight_Blue="#27324a", Pearl_Blue="#b7c4d2")
colours("bowers-wilkins.pi8", Anthracite_Black=same, Midnight_Blue="#27324a", Dove_White="#e9e7e2", Jade_Green="#4f7264", Dark_Burgundy="#54242c", Pale_Mauve="#cbb4b8")

# Google, HONOR, HUAWEI
colours("google.pixel-buds-a", Clearly_White=same, Dark_Olive="#5a6352", Charcoal="#4a4c50", Sea="#a9cbd2")
colours("google.pixel-buds-pro", Charcoal=same, Coral="#ee7f6b", Fog="#b9c9d0", Lemongrass="#dfe08f", Bay="#7fb2e6", Porcelain="#f0ede6")
colours("google.pixel-buds-pro-2", Hazel=same, Porcelain="#efece5", Peony="#ee6f8a", Wintergreen="#b5d8bf", Moonstone="#77818f", Olive="#6a6f55")
colours("google.pixel-buds-2a", Iris=same, Hazel="#8d9286", Fog="#b9c9d0", Berry="#c8506b")
colours("honor.earbuds-3-pro", Grey=same, White=W)
colours("honor.earbuds-x10-pro", Titanium_Silver=same, Pearl_White="#f0efec")
colours("huawei.freebuds-7", Orange=same, Black=K, White=W, Purple="#b4a3d3")
colours("huawei.freebuds-7i", Pink=same, White=W, Black=K)
colours("huawei.freebuds-pro-4", Spruce_Green=same, Obsidian_Black=(K, dict(case=dict(finish="gloss"))), Snow_White=(W, dict(case=dict(finish="gloss"))))
colours("huawei.freebuds-pro-5", Blue=same, Sand=("#d9c7ae", dict(case=dict(finish="satin"))), White=(W, dict(case=dict(finish="satin"))), Gray=("#8b8e93", dict(case=dict(finish="satin"))))
colours("huawei.freebuds-se-4-anc", Black=(K, dict(case=dict(color=K))), White=(W, dict(case=dict(color=W))))
colours("huawei.freeclip", Purple=same, Black=K, Beige="#e3d6c2")

# JBL, Jabra, Marshall
colours("jbl.wave-beam-2", White=same, Black=K)
colours("jbl.tune-780nc", Lavender=same, Black=K, White=W)
colours("jbl.tune-720bt", Black=same, Blue="#3a5688", White=W)
colours("jbl.tune-770nc", Purple=same, Black=K, Blue="#3a5688", White=W)
colours("jbl.tour-pro-3", Black=same, Latte="#cdb69c")
colours("jbl.tour-one-m3", Black=same, Blue="#3c4d6b", Latte="#cdb69c")
colours("jbl.live-beam-3", Purple=same, Black=K, Silver="#c6c9cd", Blue="#5f7fae")
colours("jabra.elite-10", Cream=same, Cocoa="#8b6552", Titanium_Black="#3b3d42", Gloss_Black=("#1b1c1f", dict(finish="gloss")), Matte_Black=K)
colours("jabra.elite-8-active", Navy=same, Black=K, Dark_Grey="#55585d", Caramel="#b98a5e")

# MOONDROP, Motorola
colours("moondrop.edge", White=same, Grey="#8d9095")
colours("moondrop.pudding", Yellow=same, Grey="#a6a9ad", Beige="#e5d9c4", Black=K)
colours("moondrop.space-travel-2", Orange=same, Green="#7fa37f", White=W, Black=(K, dict(case=dict(color="#2b2c30"))))
colours("motorola.moto-buds-plus", Forest_Gray=same, Beach_Sand="#d8c9b3")

# Nothing and CMF
colours("nothing.cmf-buds", Dark_Grey=same, Light_Grey=("#cfd0ce", dict(mark="#9a9da2", case=dict(dial="#b9bcc1"))), Orange=("#e2622b", dict(mark="#b84a1c", case=dict(dial="#c9ccd0"))))
colours("nothing.cmf-buds-2", Light_Green=same, Black="#2c2d31", Orange="#e2622b")
colours("nothing.cmf-buds-2-plus", Blue=same, Light_Grey="#cfd0ce")
colours("nothing.cmf-buds-2a", Orange=same, Light_Grey="#cfd0ce", Dark_Grey="#45474c")
colours("nothing.cmf-buds-pro-2", Blue=same, Dark_Grey="#3e4045", Light_Grey="#cfd0ce", Orange="#e2622b")
colours("nothing.ear-a", Yellow=same, Black=("#26272b", dict(clear="#26272b", inner="#3a3c41", case=dict(color="#26272b", inner="#26272b"))), White=(W, dict(clear=W, inner="#dfe0de", case=dict(color=W, inner=W))))
colours("nothing.ear-3", White=same, Black=(K, dict(clear="#1b1c1f", inner="#2b2d31", case=dict(color=K, inner="#1d1f22"))))
colours("nothing.ear-3a", Pink=same, White=(W, dict(case=dict(color=W, inner=W))), Black=("#26272b", dict(case=dict(color="#26272b", inner="#26272b"))), Yellow=("#f2cf38", dict(case=dict(color="#f2cf38", inner="#f2cf38"))))
colours("nothing.headphone-1", White=same, Black=("#3a3c40", dict(window="#26282c", armc="#6b6f75")))

# OnePlus, OPPO, realme
colours("oneplus.buds-clip", Twilight_Rose=same, Pearl_White="#ecebe6", Pebble_Gray="#8f9297")
colours("oneplus.buds-pro-3", Lunar_Radiance=same, Midnight_Opus="#2a2b2f", Sapphire_Blue=("#33507f", dict(case=dict(finish="matte"))))
colours("oneplus.buds-pro-4", Titanium_Shadow=same, Polar_White="#ecece9")
colours("oneplus.nord-buds-3-pro", Soft_Jade=same, Starry_Black="#26282c")
colours("oneplus.nord-buds-3r", Aura_Blue=same, Ash_Black="#2c2e32")
colours("oneplus.nord-buds-4", Astral_Teal=same, Stellar_Black="#25262a")
colours("oppo.enco-air5", Glossy_White=same, Midnight_Black=K)
colours("oppo.enco-air5-pro", Matte_Black=same, Pearl_White="#eeede9")
colours("oppo.enco-x4", Violet=same, Silver="#c9ccd0")
colours("realme.buds-air6-pro", Silver_Blue=same, Titanium_Twilight="#6d6470")
colours("realme.buds-air7", Lavender_Purple=same, Moss_Green="#7c8f72")
colours("realme.buds-air7-pro", Fire_Red=same, Sand_White="#e9e3d6", Silver_Lime="#cfd6bf", Wind_Green="#6f9a86")
colours("realme.buds-air8", Master_Gold=same, Master_Grey="#8f9196", Master_Purple="#9c8cbc")
colours("realme.buds-t200-lite", Volt_Black=same, Storm_Grey=("#8f9398", dict(disc=("#a9adb3", "metal"), case=dict(inside="#a9adb2"))), Aurora_Purple=("#a698cf", dict(disc=("#bfb4e0", "metal"), case=dict(inside="#b9add9"))))
colours("realme.buds-t300", Dome_Green=same, Stylish_Black="#25262a", Youth_White=W)
colours("realme.buds-t310", Monet_Purple=same, Agile_White=W, Vibrant_Black="#25262a")

# Samsung
colours("samsung.galaxy-buds", Yellow=same, White=W, Black=K, Silver="#c3c6cb")
colours("samsung.galaxy-buds-plus", Blue=same, White=W, Black=K, Red="#b3303a", Deep_Blue="#33466e", Pink="#e6b3bd")
colours("samsung.galaxy-buds-live", Mystic_Bronze=same, Mystic_White=W, Mystic_Black=K, Mystic_Blue="#3f5678")
colours("samsung.galaxy-buds-pro", Phantom_Violet=same, Phantom_Black=K, Phantom_Silver="#c3c6cb", Phantom_White=W)
colours("samsung.galaxy-buds2", Olive=same, White=(W, dict(tip=W)), Graphite="#4b4d52", Lavender="#c7b7dd", Onyx=K)
colours("samsung.galaxy-buds2-pro", Bora_Purple=same, Graphite="#4b4d52", White=W)
colours("samsung.galaxy-buds-fe", White=same, Graphite="#4b4d52", Black=K)
colours("samsung.galaxy-buds-core", Black=same, White=W)
colours("samsung.galaxy-buds3", Silver=same, White=W)
colours("samsung.galaxy-buds3-pro", Silver=same, White=W)
colours("samsung.galaxy-buds3-fe", Grey=same, Black=K)
colours("samsung.galaxy-buds4", Black=same, White=W)
colours("samsung.galaxy-buds4-pro", White=same, Black=K, Pink_Gold="#dcb3a4")

# Sennheiser, Sony
colours("sennheiser.accentum", White=same, Black=K)
colours("sennheiser.momentum-4", White=same, Black=(K, dict(bandc="#4a4c51")), Denim=("#47597a", dict(bandc="#6d7b94")), Black_Copper=("#25262a", dict(armc="#b8805a", bandc="#4a4c51")))
colours("sennheiser.momentum-5", Denim=same, Bronze="#8b6a4e", Lavender="#b3a7cc")
colours("sennheiser.momentum-true-wireless-4", Black_Copper=same, Black_Graphite=("#23252a", dict(face=("#4d5157", "metal"), ring="#3b3e44")), Metallic_Silver=("#d3d5d8", dict(face=("#c9ccd0", "metal"), ring="#aeb2b7")))
colours("sony.linkbuds-s", Desert_Sand=same, Black=K, White=W, Earth_Blue="#6d8ca6")
colours("sony.linkbuds-fit", Green=same, Black=K, White=W, Violet="#a69bc6", Pink="#e3b6b6")
colours("sony.wf-1000xm5", Smoky_Pink=same, Black=K, Platinum_Silver="#d3cfc7")
colours("sony.wf-1000xm6", Platinum_Silver=same, Black=K)
colours("sony.wf-c510", Blue=same, White=W, Black=K, Yellow="#e6cf7a")
colours("sony.wf-c710n", Glass_Blue=same, Black=(K, dict(face=("#2b2d31", "gloss"))), White=(W, dict(face=(W, "gloss"))), Pink=("#e6b8bb", dict(face=("#efcacb", "gloss"))))
colours("sony.wh-1000xm5", Platinum_Silver=same, Black=K, Midnight_Blue="#2f3c55", Smoky_Pink="#cda79d")
colours("sony.wh-1000xm6", Midnight_Blue=same, Black=K, Platinum_Silver="#d3cfc7", Sand_Pink="#dcb8a8", Sandstone="#b7a48b", Olive_Gray="#74775f")

# Soundcore, Shokz
colours("soundcore.aeroclip", Rosy_Brown=same, Midnight="#26282d", Glacier_Blue="#a9c3d6", Champagne_Mist="#dcccb2")
colours("soundcore.aerofit-2", Black=same, White=W, Minty_Green="#b5d6c3", Midnight_Blue="#2e3c5a")
colours("soundcore.c50i", Purple=same, Midnight_Black=K, Pearl_White="#eeedea")
colours("soundcore.liberty-4-nc", Light_Blue="#a9c8e4", Velvet_Black=K, Navy_Blue="#2c3a59", Clear_White=W, Pastel_Pink="#edc4c9")
colours("soundcore.liberty-4-pro", Light_Blue=same, Glossy_Black="#1f2023", White=W)
colours("soundcore.liberty-5", Pink=same, Black=K, White=W, Navy_Blue="#2c3a59")
colours("soundcore.life-q30", Black=same, Midnight_Blue="#2b3857", Sakura_Pink="#ecc7cc", White=W)
colours("soundcore.p40i", Purple=same, Black=K, Oat_White="#ebe6da", Navy_Blue="#2c3a59")
colours("soundcore.q20i", Blue=same, Black=K, Pink="#e9c0c4", White=W)
colours("soundcore.sleep-a30", Moonlit_White=same, Mist_Green="#a9bfae")
colours("soundcore.space-a40", Navy_Blue=same, Black=K, White=W, Fresh_Green="#a9cdb4")
colours("soundcore.space-one-pro", Cream_White=same, Jet_Black=K)
colours("soundcore.space-q45", Blue=same, Black=K, White=W)
colours("soundcore.sport-x20", Black=same, White=W, Green="#9dbf9f")
colours("soundcore.v20i", White=same, Blue="#8fb0d6")
colours("soundpeats.clip1", Grey=same)
colours("shokz.openfit-2", Black=same, Silver="#c9ccd0")

# TOZO, Xiaomi, Noise
colours("tozo.t6", Black=same, Blue="#33507f", Green="#5e7d63", White=W, Champagne="#dcc8a4", Rose_Gold="#dcaaa0")
colours("xiaomi.redmi-buds-6-pro", Lavender_Purple=same, Glacier_White=(W, dict(finish="gloss", case=dict(finish="gloss"))), Space_Black=K)
colours("xiaomi.redmi-buds-6-active", Black=same, White=W, Blue="#8fb3da", Pink="#ecc3c8")
colours("xiaomi.buds-5", Titan_Gray=same, Graphite_Black="#2b2c30", Ceramic_White=W)
colours("xiaomi.buds-5-pro", Titan_Gray=same, Ceramic_White=W)
colours("noise.buds-vs104", Charcoal_Black=same, Mint_Green="#a7d6c1", Snow_White=W)
colours("beats.studio-buds", Beats_Red=same, Black=K, White=W, Moon_Gray="#8b8f96", Ocean_Blue="#3e6f9e", Sunset_Pink="#e59aa2")
colours("beats.fit-pro", Stone_Purple=same, Beats_Black=K, Beats_White=W, Sage_Gray="#a3aa9b")
colours("beats.powerbeats-pro-2", Jet_Black=same, Quick_Sand="#dccfba", Hyper_Purple="#7a5cc0", Electric_Orange="#f0612b")
colours("beats.solo-buds", Transparent_Red=same, Matte_Black=(K, dict(case=dict(clear=False, color=K, finish="matte"))), Storm_Gray=("#6b6f76", dict(case=dict(clear=False, color="#6b6f76", finish="matte"))), Arctic_Purple=("#b6abce", dict(case=dict(clear=False, color="#b6abce", finish="matte"))))
colours("xiaomi.redmi-buds-5-pro", Aurora_Purple=same, Midnight_Black=K, Moonlight_White=W)
colours("xiaomi.redmi-buds-6", Coral_Green=same, Night_Black=K, Cloud_White=W)
colours("xiaomi.buds-4-pro", Space_Black=same, Star_Gold="#cfc4b0")
colours("jabra.elite-4", Dark_Gray=same, Navy="#2c3b57", Lilac="#c3b2d0", Light_Beige="#ddd2c0")
colours("jabra.elite-4-active", Navy=same, Black=K, Light_Mint="#b9d8cb")
colours("jbl.tune-520bt", Black=same, White=W, Blue="#3a5688", Purple="#b9a9d8")
colours("edifier.w820nb-plus", Gray=same, Black=K, Ivory="#e9e4d8", Blue="#33507f", Green="#7c9484")
colours("zero-lifestyle.nebula", Royal_Blue=same, Charcoal_Black=("#25272b", dict(tip="#17181a")), Creamy_Beige=("#dccdb4", dict(tip="#efe8da")))
colours("zero-lifestyle.quantum-zbuds", Jet_Black=same, Aurora_Green="#2f6b57", Blazing_Red="#b0272d", Glacier_Blue="#8fb3cd", Calm_Beige="#d8c6aa")
colours("edifier.w830nb", Sand_White=same, Black=K, Gray="#85898f")
colours("marshall.monitor-iii-anc", Black=same, Cream="#e7dcc6")
colours("bang-olufsen.beoplay-ex", Black_Anthracite=same, Gold_Tone="#d6bf9c", Anthracite_Oxygen="#5f7486")
colours("bowers-wilkins.pi6", Storm_Grey=same, Cloud_Grey="#d7d6d2", Forest_Green="#4a6152", Glacier_Blue="#a9bfce")
colours("technics.eah-az80", Black=same, Silver="#c9ccd0")
colours("shokz.opendots-one", Black=same, Gray="#cfc8bb", Pink="#e4bfc0")
COLOURS.pop("soundpeats.clip1")  # one colour is no choice


def _rgb(c): return [int(c[i:i + 2], 16) / 255 for i in (1, 3, 5)]
def _hex(v): return "#" + "".join(f"{round(max(0, min(1, x)) * 255):02x}" for x in v)


def repainted(m, body, changes):
    """The model in another colour: what had the body's colour, or a shade of it, moves along; metal and black parts stay."""
    import colorsys
    if body is None and not changes:
        return m
    old = m["color"]
    body = body or old
    h0, l0, s0 = colorsys.rgb_to_hls(*_rgb(old))
    a, b = _rgb(old), _rgb(body)

    def related(c):
        h, l, s = colorsys.rgb_to_hls(*_rgb(c))
        if c == old:
            return True
        if min(s * (1 - abs(2 * l - 1)), s0 * (1 - abs(2 * l0 - 1))) > 0.07:  # both have a colour: the same one?
            return min(abs(h - h0), 1 - abs(h - h0)) < 0.09
        return s * (1 - abs(2 * l - 1)) < 0.09 and s0 * (1 - abs(2 * l0 - 1)) < 0.09 and abs(l - l0) < 0.22

    def moved(c):
        if not related(c):
            return c
        d = max(-0.18, min(0.14, sum(_rgb(c)) / 3 - sum(a) / 3))  # as much lighter or darker as it was
        return _hex([y + d * (0.3 if max(b) > 0.88 and d > 0 else 1) for y in b])

    PAINTED = ("color", "pad", "armc", "bandc", "bar", "bud", "cord", "arm", "front", "rear", "wing", "face", "panel", "lid", "inside", "disc", "dot", "ring", "cap", "clear", "tint")

    def walk(d, case=False):
        out = {}
        for k, v in d.items():
            if k == "tip" and isinstance(v, str):
                out[k] = moved(v) if related(v) else None  # None: black or white, whichever suits the new colour
                if out[k] is None:
                    out.pop(k)
            elif k in PAINTED and isinstance(v, str) and v.startswith("#"):
                out[k] = moved(v)
            elif k in PAINTED and isinstance(v, tuple):
                out[k] = (moved(v[0]), v[1])
            else:
                out[k] = v
        return out

    new = walk(m)
    if m["case"]:
        new["case"] = walk(m["case"])
    changes = dict(changes)
    if new["case"]:
        new["case"].update(changes.pop("case", {}))
    new.update(changes)
    return new


# Measured one by one from pictures of the real thing (seven.py), not put together from a few words
for id, made, more in (
    ("audionic.paradox-e", "paradox", dict(stand=(13.5, -1, 27, 6, -8), seat=13.5)),
    ("zero-lifestyle.quantum-zbuds", "quantum", dict(studio=3, stand=(13.6, -1, 46, 1, -4), seat=17)),
    ("nothing.cmf-buds", "cmf", dict(stand=(15, -1, 48, 3, -10))),
    ("zero-lifestyle.nebula", "nebula", dict(stand=(13, -1, 31, 7, -8), seat=12)),
    ("realme.buds-t200-lite", "realme", dict(stand=(14, -1, 28, 7, -8), seat=10)),
    ("bose.qc-headphones", "bose", dict(yaw=-50)),
    ("microsoft.modern-wireless-headset", "modern", dict(yaw=-46, fill=0.85)),
    # the other ones people use most
    ("apple.airpods-pro", "airpro", dict(stand=(13, -1, 28, 6, -8), seat=10)),
    ("apple.airpods-4", "airfour", dict(stand=(12, -1, 28, 6, -8), seat=10)),
    ("samsung.galaxy-buds3-pro", "blade", dict(stand=(13, -1, 28, 6, -8), seat=10)),
    ("samsung.galaxy-buds-fe", "egg", dict(stand=(13, -1, 30, 6, -8), seat=5)),
    ("sony.wf-1000xm5", "xm", dict(stand=(14, -1, 26, 6, -8), seat=7)),
    ("sony.wh-1000xm5", "xm", dict(yaw=-46)),
    ("sony.wh-1000xm4", "fork", dict(yaw=-46)),
    ("sony.wh-1000xm3", "fork", dict(yaw=-46)),
    ("sony.wh-ch520", "tongue", dict(yaw=-46)),
    ("jbl.tune-520bt", "disc", dict(yaw=-50)),
    ("jbl.tune-720bt", "disc", dict(yaw=-50, cups=(36, 40, 2.1))),
    ("jbl.tune-770nc", "disc", dict(yaw=-50, cups=(36, 41, 2.15))),
    ("apple.airpods-max", "max", dict(yaw=-40)),
    ("samsung.galaxy-buds2", "egg", dict(stand=(13, -1, 30, 6, -8), seat=5)),
    ("samsung.galaxy-buds2-pro", "egg", dict(stand=(13, -1, 30, 6, -8), seat=5, pro=True)),
    ("apple.airpods", "airfour", dict(stand=(12, -1, 28, 6, -8), seat=10)),
    ("apple.airpods-5", "airfour", dict(stand=(12, -1, 28, 6, -8), seat=10)),
    ("samsung.galaxy-buds3", "blade", dict(stand=(13, -1, 28, 6, -8), seat=10, open_=True)),
    ("samsung.galaxy-buds4-pro", "slab", dict(stand=(13, -1, 32, 6, -8), seat=13, foil="#9ea3a8", case=dict(flat=(25.6, 25.6, 14.2, -1.0, 13.0, 7.0), smoke="#9aa1a8", rough=0.42))),
    ("soundcore.p20i", "slab", dict(stand=(14, -1, 33, 6, -8), seat=13, case=dict(flat=(30.5, 24.5, 14.6, 1.0, 17.0, 10.0), rough=0.46))),
    ("soundcore.r50i", "slab", dict(stand=(14, -1, 33, 6, -8), seat=13, round=True, case=dict(flat=(30.5, 25.0, 14.6, 1.0, 14.0, 8.0), rough=0.46, bar=True))),
    ("oneplus.buds-3", "leaf", dict(stand=(13, -1, 33, 6, -8), seat=13, case=dict(flat=(29.4, 25.0, 12.9, 1.0, 14.0, 8.5), rough=0.46, name="ONEPLUS", high=3.6, wide=22.0))),
    ("realme.buds-t300", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=9, case=dict(made="front", size=(31.5, 23.0, 13.4), cut=(6.5, 17.5, 9.5), name="realme", high=5.4, wide=16.5, at=-5.0))),
    ("sony.wf-1000xm4", "disc", dict(stand=(14, -1, 26, 6, -8), seat=7)),
    ("nothing.cmf-buds-pro-2", "cmf", dict(stand=(15, -1, 48, 3, -10))),
    ("realme.buds-t110", "realme", dict(stand=(14, -1, 30, 7, -8), seat=10, plain=True, case=dict(made="front", size=(32.0, 24.5, 14.6), cut=(7.6, 0, 2.5), name="realme", high=4.0, wide=13.0, at=0.5, lamp=(0, 20), light="#58ff5a", rise=0.9))),
    ("oneplus.nord-buds-3-pro", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=10, steel=0.1, case=dict(made="front", size=(32.0, 24.0, 14.0), cut=(7.0, 0, 2.6), name="ONEPLUS", high=3.2, wide=17.5, weight=0.2, at=0.5, lamp=(0, 15), light="#58ff5a"))),
    ("jbl.tune-buds", "oval", dict(stand=(14, -1, 30, 6, -8), seat=9, case=dict(size=(32.0, 24.0, 15.0), cut=(7.0, 17.0, 11.0), name="JBL", high=7.0, wide=14.5, weight=0.22, at=-9.0, bars=True))),
    ("jbl.wave-buds-2", "oval", dict(stand=(14, -1, 30, 6, -8), seat=7, case=dict(size=(31.0, 20.0, 15.0), cut=(6.0, 19.0, 11.0), name="JBL", high=7.0, wide=14.0, weight=0.22, at=-7.0))),
    ("google.pixel-buds-pro-2", "disc", dict(stand=(14, -1, 32, 6, -8), seat=12, small=True, case=dict(made="front", size=(31.6, 25.0, 12.5), cut=(9.5, 0, 2.35), lining="#1c1d1f", rise=0.5))),
    ("beats.studio-buds-plus", "bar", dict(stand=(15, -1, 31, 6, -8), seat=9, case=dict(size=(36.0, 25.5, 12.8), cut=(7.5, 0, 2.6), name="b", high=7.6, weight=0.17, at=-3.5, lamp=(0, 20.5)))),
    ("huawei.freebuds-6i", "slab", dict(stand=(14, -1, 30, 6, -8), seat=10, name="HUAWEI", gloss=True, case=dict(made="front", size=(31.0, 24.0, 13.3), cut=(7.0, 0, 2.5)))),
    ("sony.wh-1000xm6", "xm", dict(yaw=-46, broad=12.0)),
    ("soundcore.p30i", "slab", dict(stand=(14, -1, 30, 6, -8), seat=10, round=True, case=dict(made="front", size=(33.0, 22.0, 13.2), cut=(7.0, 15.0, 9.5)))),
    ("realme.buds-t200", "realme", dict(stand=(14, -1, 30, 7, -8), seat=10, case=dict(made="front", size=(31.5, 24.0, 14.2), cut=(7.4, 0, 2.7), lamp=(0, 19), light="#58ff5a", rise=0.9))),
    ("realme.buds-air7", "slab", dict(stand=(14, -1, 31, 6, -8), seat=13, round=True, gloss=True, case=dict(made="slab", flat=(31.0, 25.0, 13.0, 1.5, 9.0, 4.5), rough=0.34, bar=True, light="#4dff5c"))),
    ("oneplus.buds-pro-3", "leaf", dict(stand=(13, -1, 33, 6, -8), seat=13, dip="#8d9096", case=dict(flat=(32.4, 26.2, 13.0, 1.0, 13.0, 8.0), rough=0.50, name="ONEPLUS", high=3.6, wide=22.0))),
    ("oppo.enco-air3-pro", "realme", dict(stand=(14, -1, 30, 7, -8), seat=10, plain=True, case=dict(made="front", size=(33.0, 24.0, 13.2), cut=(8.0, 0, 2.5), name="oppo", high=4.6, wide=13.0, at=0.0, lamp=(0, 15)))),
    ("sony.wh-ch720n", "tongue", dict(yaw=-46, cups=(1.2, 1.4))),
    ("sony.wf-c510", "button", dict(stand=(13, -1, 24, 6, -8), seat=7, case=dict(pill=(30.5, 17.5, 15.0, 5.0)))),
    ("sony.wf-c500", "button", dict(stand=(14, -1, 24, 6, -8), seat=7, case=dict(pill=(40.0, 17.5, 15.5, 5.0)))),
    ("soundcore.q20i", "disc", dict(yaw=-50, cups=(36, 40, 2.1), name="none", arm_=9.5)),
    ("samsung.galaxy-buds-core", "egg", dict(stand=(13, -1, 30, 6, -8), seat=5, wing=True)),
    ("beats.studio-buds", "bar", dict(stand=(15, -1, 31, 6, -8), seat=9, case=dict(size=(36.0, 25.5, 12.8), cut=(7.5, 0, 2.6), name="b", high=7.6, weight=0.17, at=-3.5, lamp=(0, 20.5)))),
    ("jbl.live-670nc", "disc", dict(yaw=-50, cups=(33.5, 35, 2.05))),
    ("sony.wh-1000xm2", "fork", dict(yaw=-46)),
    ("nothing.headphone-1", "plate", dict(yaw=-50)),
    ("xiaomi.redmi-buds-5-pro", "slab", dict(stand=(14, -1, 30, 6, -8), seat=10, round=True, gloss=True, case=dict(made="front", size=(32.0, 24.0, 13.5), cut=(7.0, 0, 2.7), line=4.6))),
    ("xiaomi.redmi-buds-6-pro", "slab", dict(stand=(14, -1, 30, 6, -8), seat=10, round=True, gloss=True, case=dict(made="front", size=(32.0, 24.5, 13.5), cut=(7.0, 0, 2.7), line=4.0))),
    ("oneplus.nord-buds-2", "slab", dict(stand=(15, -1, 32, 6, -8), seat=13, dial=True, case=dict(made="slab", flat=(33.8, 18.5, 14.4, 2.0, 18.4, 5.5), rough=0.46, name="ONEPLUS", high=3.6, wide=21.0))),
    ("oneplus.nord-buds-2r", "slab", dict(stand=(15, -1, 32, 6, -8), seat=13, dial=True, case=dict(made="slab", flat=(33.8, 18.5, 14.4, 2.0, 18.4, 5.5), rough=0.46, name="ONEPLUS", high=3.6, wide=21.0))),
    ("realme.buds-t310", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=9, cap="#c9ccd0", case=dict(made="front", size=(31.5, 23.5, 13.6), cut=(7.0, 18.0, 10.0), name="realme", high=4.6, wide=14.0, at=-2.0, lamp=(0, 21), light="#58ff5a"))),
    ("realme.buds-t100", "realme", dict(stand=(14, -1, 30, 7, -8), seat=10, plain=True, case=dict(made="front", size=(32.0, 24.5, 14.6), cut=(7.6, 0, 2.5), name="realme", high=4.0, wide=13.0, at=0.5, lamp=(0, 20), light="#58ff5a", rise=0.9))),
    ("jbl.wave-beam-2", "slab", dict(stand=(14, -1, 30, 6, -8), seat=10, round=True, name="JBL", name_=(3.6, 7.6, -9.0), case=dict(made="front", size=(32.0, 24.0, 14.0), cut=(7.0, 0, 3.0), name="JBL", high=6.6, wide=14.0, weight=0.22, at=-5.5, lamp=(0, 4.5), light="#58ff5a"))),
    ("jbl.tune-beam-2", "slab", dict(stand=(14, -1, 30, 6, -8), seat=10, round=True, name="JBL", name_=(3.6, 7.6, -9.0), case=dict(made="front", size=(32.0, 24.0, 14.0), cut=(7.0, 0, 3.0), name="JBL", high=6.6, wide=14.0, weight=0.22, at=-8.0, bars=True))),
    ("huawei.freebuds-se-2", "airfour", dict(stand=(12, -1, 29, 6, -8), seat=10, case=dict(made="front", size=(26.0, 24.5, 11.5), cut=(8.0, 13.0, 7.5), name="HUAWEI", high=3.6, wide=17.0, at=2.0, lamp=(0, 22), light="#58ff5a", finish="gloss"))),
    ("oppo.enco-buds2", "realme", dict(stand=(13, -1, 30, 7, -8), seat=10, plain=True, case=dict(made="front", size=(29.0, 25.5, 14.5), cut=(7.0, 0, 2.25), name="oppo", high=4.6, wide=12.5, at=2.0, lamp=(0, 19)))),
    ("nothing.ear", "window", dict(stand=(13, -1, 32, 6, -8), seat=13, case=dict(made=None))),
    ("nothing.ear-2", "window", dict(stand=(13, -1, 32, 6, -8), seat=13, case=dict(made=None))),
    ("nothing.ear-1", "window", dict(stand=(13, -1, 32, 6, -8), seat=13, case=dict(made=None))),
    ("nothing.ear-a", "window", dict(stand=(14, -1, 32, 6, -8), seat=13, case=dict(made=None))),
    ("nothing.cmf-headphone-pro", "puck", dict(yaw=-50)),
    ("soundcore.life-q30", "tongue", dict(yaw=-46, cups=(1.2, 1.38), name="none")),
    ("soundcore.life-q35", "tongue", dict(yaw=-46, cups=(1.2, 1.38), name="none")),
    ("soundcore.liberty-4-nc", "slab", dict(stand=(14, -1, 30, 6, -8), seat=10, name="soundcore", name_=(1.9, 10.5, -11.0), case=dict(made="front", size=(30.5, 24.0, 14.5), cut=(6.5, 0, 2.6), badge=True))),
    ("soundcore.p40i", "slab", dict(stand=(14, -1, 33, 6, -8), seat=13, round=True, gloss=True, case=dict(made="slab", flat=(29.0, 27.5, 14.5, 1.0, 17.0, 10.0), rough=0.46))),
    ("nothing.cmf-buds-2", "cmf", dict(stand=(14, -1, 32, 6, -8), seat=13, case=dict(made="slab", flat=(27.0, 27.0, 12.5, 1.0, 8.5, 4.0), rough=0.46))),
    ("nothing.cmf-buds-2-plus", "cmf", dict(stand=(14, -1, 32, 6, -8), seat=13, case=dict(made="slab", flat=(27.0, 27.0, 12.5, 1.0, 8.5, 4.0), rough=0.46))),
    ("nothing.cmf-buds-2a", "cmf", dict(stand=(14, -1, 32, 6, -8), seat=13, case=dict(made="slab", flat=(27.0, 27.0, 12.5, 1.0, 8.5, 4.0), rough=0.46))),
    ("realme.buds-air6", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=9, cap="#c9ccd0", case=dict(made="front", size=(32.5, 24.0, 13.8), cut=(6.5, 0, 2.5), name="realme", high=4.4, wide=13.5, at=0.0, lamp=(0, 17), finish="pearl"))),
    ("sony.wf-c700n", "button", dict(stand=(14, -1, 24, 6, -8), seat=7, case=dict(pill=(37.0, 19.0, 15.0, 5.5)))),
    ("samsung.galaxy-buds3-fe", "slab", dict(stand=(13, -1, 28, 6, -8), seat=10, case=dict(made="blade"))),
    ("samsung.galaxy-buds4", "slab", dict(stand=(13, -1, 32, 6, -8), seat=13, open_=True, foil="#9ea3a8", case=dict(flat=(25.6, 25.6, 14.2, -1.0, 13.0, 7.0), smoke="#6f757b", rough=0.42))),
    ("oneplus.nord-buds-3", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=10, steel=0.1, case=dict(made="front", size=(31.0, 24.0, 13.5), cut=(7.0, 0, 2.5), name="ONEPLUS", high=2.9, wide=16.0, weight=0.2, aside=5.0, at=-1.5, lamp=(0, 18), light="#58ff5a", finish="gloss"))),
    ("xiaomi.redmi-buds-6-active", "slab", dict(stand=(13, -1, 31, 6, -8), seat=13, round=True, gloss=True, open_=True, foil="#aeb3b8", case=dict(made="slab", flat=(25.5, 25.5, 11.8, 1.0, 9.0, 4.0), smoke="#c5cacf", rough=0.3))),
    ("google.pixel-buds-a", "disc", dict(stand=(12, -1, 38, 6, -8), seat=17, small=True, case=dict(made="front", size=(24.0, 31.5, 12.5), cut=(14.5, 0, 2.35), rise=0.8))),
    ("google.pixel-buds-pro", "disc", dict(stand=(14, -1, 32, 6, -8), seat=12, small=True, case=dict(made="front", size=(31.6, 25.0, 12.5), cut=(9.5, 0, 2.35), lining="#1c1d1f", rise=0.5))),
    ("google.pixel-buds-2a", "disc", dict(stand=(14, -1, 32, 6, -8), seat=12, small=True, case=dict(made="front", size=(28.6, 25.0, 12.2), cut=(9.5, 0, 2.35), lining="#1c1d1f", rise=0.5))),
    ("bose.qc-ultra-headphones", "bose", dict(yaw=-50)),
    ("bose.qc-ultra-headphones-2", "bose", dict(yaw=-50)),
    ("bose.qc-headphones-2", "bose", dict(yaw=-50)),
    ("bose.qc45", "bose", dict(yaw=-50)),
    ("bose.qc35-ii", "bose", dict(yaw=-50)),
    ("bose.qc35", "bose", dict(yaw=-50)),
    ("bose.qc-ultra-earbuds-2", "tablet", dict(stand=(14, -1, 38, 6, -8), seat=13, case=dict(size=(29.7, 29.0, 13.4), cut=(9.5, 17.0, 10.0)))),
    ("bose.qc-earbuds-2", "tablet", dict(stand=(14, -1, 38, 6, -8), seat=13, case=dict(size=(29.7, 29.0, 13.4), cut=(9.5, 17.0, 10.0)))),
    ("sennheiser.momentum-4", "xm", dict(yaw=-46, name="none")),
    ("sennheiser.hdb-630", "xm", dict(yaw=-46, name="none")),
    ("edifier.w820nb-plus", "disc", dict(yaw=-50, cups=(36, 41, 2.1), name="none", arm_=10.0)),
    ("haylou.s35-anc", "disc", dict(yaw=-50, cups=(36.5, 42, 2.15), name="none", arm_=11.0)),
    ("jbl.tour-one-m3", "disc", dict(yaw=-50, cups=(37, 42, 2.15), high=6.5, wide=12.5, arm_=10.0)),
    ("jbl.tune-780nc", "disc", dict(yaw=-50, cups=(36, 41, 2.15))),
    ("huawei.freebuds-pro-4", "slab", dict(stand=(14, -1, 29, 6, -8), seat=10, name="HUAWEI", gloss=True, case=dict(made="front", size=(32.0, 23.0, 12.0), cut=(7.0, 0, 2.4)))),
    ("jbl.live-beam-3", "slab", dict(stand=(14, -1, 38, 6, -8), seat=17, round=True, gloss=True, name="JBL", name_=(3.2, 6.8, -16.5), case=dict(made="front", size=(31.5, 24.5, 14.5), cut=(13.5, 16.0, 9.5), name="JBL", high=3.6, wide=7.5, weight=0.22, at=-13.5, screen=True))),
    ("jbl.tour-pro-3", "slab", dict(stand=(14, -1, 38, 6, -8), seat=17, round=True, name="JBL", name_=(3.2, 6.8, -16.5), case=dict(made="front", size=(33.0, 25.0, 14.5), cut=(13.5, 16.0, 9.5), name="JBL", high=3.6, wide=7.5, weight=0.22, at=-13.5, screen=True))),
    ("realme.buds-air-5", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=9, case=dict(made="front", size=(32.0, 24.0, 14.0), cut=(6.5, 0, 2.7), name="realme", high=4.4, wide=13.5, at=-1.0, lamp=(0, 20), light="#58ff5a", lining="#17181a", finish="pearl"))),
    ("oneplus.buds-4", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=10, steel=0.3, case=dict(made="front", size=(32.0, 24.0, 13.5), cut=(6.5, 0, 2.55), name="ONEPLUS", high=3.0, wide=16.5, weight=0.2, at=0.0, lamp=(0, 15)))),
    ("oneplus.buds-pro-2", "leaf", dict(stand=(13, -1, 33, 6, -8), seat=13, dip="#7d8288", case=dict(flat=(30.5, 24.5, 12.5, 1.0, 12.0, 8.0), rough=0.46, name="ONEPLUS", high=3.6, wide=22.0))),
    ("oneplus.buds-pro-2r", "leaf", dict(stand=(13, -1, 33, 6, -8), seat=13, dip="#7d8288", case=dict(flat=(30.5, 24.5, 12.5, 1.0, 12.0, 8.0), rough=0.46, name="ONEPLUS", high=3.6, wide=22.0))),
    ("xiaomi.buds-5", "slab", dict(stand=(13, -1, 30, 6, -8), seat=10, round=True, gloss=True, open_=True, foil="#c6cacd", case=dict(made="front", size=(29.0, 24.0, 12.5), cut=(6.0, 0, 2.35), finish="pearl"))),
    ("sony.linkbuds-s", "disc", dict(stand=(13, -1, 25, 6, -8), seat=8, small=True, case=dict(pill=(30.0, 21.0, 14.0, 5.0)))),
    ("sony.wf-c710n", "button", dict(stand=(14, -1, 24, 6, -8), seat=7, case=dict(pill=(33.0, 20.0, 14.5, 5.5)))),
    ("soundcore.a20i", "disc", dict(stand=(13, -1, 25, 6, -8), seat=7, small=True, case=dict(made="front", size=(30.0, 19.5, 14.5), cut=(5.0, 15.0, 9.5)))),
    ("soundcore.space-a40", "button", dict(stand=(13, -1, 26, 6, -8), seat=6, steel=True, case=dict(made="slab", flat=(29.5, 21.0, 13.0, 1.0, 20.5, 8.0), rough=0.46))),
    ("huawei.freebuds-5i", "slab", dict(stand=(14, -1, 30, 6, -8), seat=10, round=True, name="HUAWEI", name_=(1.9, 9.5, -14.5), case=dict(made="front", size=(31.0, 24.0, 13.5), cut=(6.5, 0, 2.35), name="HUAWEI", high=3.4, wide=16.5, at=0.5, lamp=(0, 16)))),
    ("samsung.galaxy-buds-live", "bean", dict(stand=(12, -1, 30, 6, -8), seat=6, case=dict(name="SAMSUNG", high=2.9, wide=19.0))),
    ("realme.buds-t500", "slab", dict(stand=(14, -1, 29, 6, -8), seat=9, round=True, gloss=True, case=dict(made="front", size=(31.5, 21.5, 14.0), cut=(6.0, 9.0, 5.0), name="realme", high=4.2, wide=13.0, at=-3.5, lamp=(0, 19), light="#58ff5a", lining="#17181a"))),
    ("marshall.major-v", "amp", dict(yaw=-50)),
    ("marshall.monitor-iii-anc", "amp", dict(yaw=-50, cups=(34.0, 39.0))),
    ("realme.buds-air-3", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=9, steel=0.6, case=dict(made="front", size=(31.0, 24.5, 14.0), cut=(7.0, 0, 2.45), lamp=(0, 9), light="#58ff5a", finish="pearl"))),
    ("oneplus.buds-z2", "realme", dict(stand=(15, -1, 33, 7, -8), seat=13, case=dict(made="slab", flat=(36.4, 18.4, 14.5, 1.5, 18.3, 9.0), rough=0.24, name="ONEPLUS", high=3.8, wide=23.0))),
    ("xiaomi.buds-5-pro", "leaf", dict(stand=(13, -1, 33, 6, -8), seat=13, steel=0.7, case=dict(made="slab", flat=(31.0, 25.0, 12.8, 1.0, 18.0, 10.0), rough=0.30, name="xiaomi", high=3.6, wide=14.0))),
    ("huawei.freebuds-4i", "slab", dict(stand=(13, -1, 30, 6, -8), seat=10, round=True, gloss=True, case=dict(made="front", size=(30.5, 24.0, 13.7), cut=(6.5, 0, 2.25), name="HUAWEI", high=3.0, wide=15.0, at=0.0, lamp=(0, 15), finish="gloss"))),
    ("oppo.enco-air2-pro", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=9, cap="#c9ccd0", case=dict(made="front", size=(33.5, 24.5, 12.5), cut=(6.5, 0, 2.5), lamp=(0, 5), finish="gloss"))),
    ("soundcore.life-p3", "slab", dict(stand=(14, -1, 33, 6, -8), seat=13, round=True, gloss=True, case=dict(made="slab", flat=(32.0, 24.5, 15.0, 1.0, 24.0, 13.0), rough=0.46))),
    ("jbl.tune-230nc-tws", "slab", dict(stand=(14, -1, 30, 6, -8), seat=10, round=True, name="JBL", name_=(3.6, 7.6, -9.0), case=dict(made="front", size=(32.5, 23.5, 14.5), cut=(6.5, 14.0, 8.0), name="JBL", high=7.6, wide=16.0, weight=0.22, at=-9.0, bars=True))),
    ("bose.nc-700", "xm", dict(yaw=-46, name="none")),
    ("sony.linkbuds", "ring", dict(stand=(12, -1, 30, 6, -8), seat=11, case=dict(size=(24.5, 20.5, 15.5), cut=(6.0, 15.0, 8.5)))),
    ("oraimo.freepods-4", "slab", dict(stand=(14, -1, 33, 6, -8), seat=12, round=True, foil="#e3e6ea", case=dict(made=None))),
    ("huawei.freeclip", "clip", dict(stand=(15, -1, 29, 4, -8), seat=12, case=dict(size=(30.0, 25.5, 12.8), cut=(8.0, 0, 2.2), lamp=(0, 9), light="#58ff5a", finish="pearl"))),
    ("huawei.freeclip-2", "clip", dict(stand=(15, -1, 29, 4, -8), seat=12, case=dict(size=(28.0, 25.0, 12.8), cut=(8.0, 13.5, 8.5), lamp=(0, 9), light="#58ff5a", finish="pearl"))),
    ("soundcore.aeroclip", "clip", dict(stand=(15, -1, 29, 4, -8), seat=11, case=dict(size=(30.0, 24.0, 13.5), cut=(7.0, 0, 2.5), lamp=(0, 7)))),
    ("realme.buds-air6-pro", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=9, steel=0.7, case=dict(made="front", size=(32.0, 24.0, 13.8), cut=(6.5, 0, 2.5), lamp=(0, 7), light="#58ff5a", finish="pearl"))),
    ("realme.buds-t200x", "realme", dict(stand=(14, -1, 30, 7, -8), seat=9, case=dict(made="front", size=(31.5, 23.0, 13.8), cut=(6.5, 18.0, 10.0), name="realme", high=4.8, wide=14.5, at=-3.0, lamp=(0, 20), light="#58ff5a"))),
    ("xiaomi.redmi-buds-6", "slab", dict(stand=(13, -1, 32, 6, -8), seat=13, round=True, gloss=True, case=dict(made="slab", flat=(30.5, 25.8, 12.6, 1.0, 14.0, 6.0), rough=0.34, line=5.0, name="Redmi", high=3.6, wide=12.0))),
    ("soundcore.liberty-4", "slab", dict(stand=(14, -1, 33, 6, -8), seat=13, round=True, foil="#5d6068", case=dict(made="slab", flat=(31.0, 27.0, 14.5, 1.0, 22.0, 12.0), rough=0.32, bar=True))),
    ("soundcore.space-q45", "tongue", dict(yaw=-46, cups=(1.22, 1.4), name="none")),
    ("sony.ult-wear", "disc", dict(yaw=-50, cups=(37, 42, 2.15), name="none", arm_=10.5)),
    ("sennheiser.momentum-true-wireless-3", "button", dict(stand=(15, -1, 30, 6, -8), seat=8, steel=True, case=dict(made="slab", flat=(36.0, 21.5, 16.0, 2.0, 10.0, 5.0), cloth=True, lining="#232427"))),
    ("sennheiser.momentum-true-wireless-4", "button", dict(stand=(15, -1, 30, 6, -8), seat=8, steel=True, case=dict(made="slab", flat=(36.0, 21.5, 16.0, 2.0, 10.0, 5.0), cloth=True, lining="#232427"))),
    ("nothing.cmf-buds-pro", "cmf", dict(stand=(13, -1, 32, 6, -8), seat=13, case=dict(made="slab", flat=(29.5, 29.5, 12.5, 2.0, 29.4, 2.6), rough=0.46, line=2.6))),
    ("nothing.ear-3", "window", dict(stand=(13, -1, 32, 6, -8), seat=13, case=dict(made=None))),
    ("xiaomi.buds-4-pro", "leaf", dict(stand=(13, -1, 33, 6, -8), seat=12, steel=0.7, case=dict(made=None))),
    ("realme.buds-air7-pro", "slab", dict(stand=(14, -1, 31, 6, -8), seat=13, round=True, gloss=True, case=dict(made="slab", flat=(31.5, 25.0, 13.0, 1.5, 11.0, 5.0), rough=0.44))),
    ("soundcore.liberty-4-pro", "slab", dict(stand=(14, -1, 33, 6, -8), seat=12, gloss=True, case=dict(made=None))),
    ("jbl.live-buds-3", "oval", dict(stand=(14, -1, 34, 6, -8), seat=15, case=dict(made="front", size=(31.5, 24.5, 14.5), cut=(13.5, 16.0, 9.5), name="JBL", high=3.6, wide=7.5, weight=0.22, at=-13.5, screen=True))),
    ("bowers-wilkins.px7-s3", "disc", dict(yaw=-50, cups=(36.5, 42, 2.1), name="none", arm_=6.0)),
    ("bowers-wilkins.px8-s2", "disc", dict(yaw=-50, cups=(36.5, 42, 2.1), name="none", arm_=6.0)),
    ("sony.wf-1000xm3", "pill", dict(stand=(15, -1, 27, 6, -8), seat=7, case=dict(pill=(40.0, 25.0, 15.5, 5.0)))),
    ("oneplus.nord-buds-4-pro", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=10, steel=0.2, case=dict(made="front", size=(30.0, 25.0, 13.0), cut=(7.0, 16.5, 5.0), name="ONEPLUS", high=3.0, wide=16.5, weight=0.2, at=0.0, lamp=(0, 16), light="#58ff5a"))),
    ("soundcore.life-note-3", "slab", dict(stand=(14, -1, 33, 6, -8), seat=13, round=True, gloss=True, case=dict(made="slab", flat=(28.5, 27.0, 15.0, 1.0, 17.0, 10.0), rough=0.34))),
    ("sennheiser.accentum", "xm", dict(yaw=-46, name="none")),
    ("sennheiser.accentum-plus", "xm", dict(yaw=-46, name="none")),
    ("samsung.galaxy-buds-pro", "egg", dict(stand=(13, -1, 30, 6, -8), seat=5, lens=True)),
    ("soundcore.space-one", "disc", dict(yaw=-50, cups=(37, 41, 2.15), name="none", arm_=9.0)),
    ("beats.studio-pro", "disc", dict(yaw=-50, cups=(37, 42, 2.15), name="b", high=17.0, wide=10.0, arm_=11.5)),
    ("beats.solo-4", "disc", dict(yaw=-50, cups=(33, 35, 2.05), name="b", high=15.0, wide=9.0, arm_=11.0)),
    ("technics.eah-az80", "button", dict(stand=(15, -1, 30, 6, -8), seat=8, steel=True, name="Technics", case=dict(made="slab", flat=(34.0, 20.0, 14.5, 1.0, 19.9, 8.0), rough=0.40, name="Technics", high=4.6, wide=24.0))),
    ("technics.eah-az100", "button", dict(stand=(15, -1, 30, 6, -8), seat=8, steel=True, name="Technics", case=dict(made="slab", flat=(34.0, 19.5, 14.0, 1.0, 19.4, 8.0), rough=0.40, name="Technics", high=4.6, wide=24.0))),
    ("jabra.elite-4", "oval", dict(stand=(14, -1, 30, 6, -8), seat=7, name="Jabra", high=2.7, wide=8.0, case=dict(made="front", size=(32.0, 19.0, 14.5), cut=(5.5, 17.0, 10.0), name="Jabra", high=4.4, wide=14.0, at=-3.0, lamp=(0, 14)))),
    ("jabra.elite-4-active", "oval", dict(stand=(14, -1, 30, 6, -8), seat=7, name="Jabra", high=2.7, wide=8.0, case=dict(made="front", size=(32.0, 19.0, 14.5), cut=(5.5, 17.0, 10.0), name="Jabra", high=4.4, wide=14.0, at=-3.0, lamp=(0, 14)))),
    ("earfun.air-pro-4", "realme", dict(stand=(14, -1, 31, 7, -8), seat=11, case=dict(made="slab", flat=(31.0, 24.0, 13.5, 1.0, 14.0, 9.0), rough=0.44))),
    ("earfun.air-pro-4-plus", "realme", dict(stand=(14, -1, 31, 7, -8), seat=11, case=dict(made="slab", flat=(31.0, 24.0, 13.5, 1.0, 14.0, 9.0), rough=0.44))),
    ("qcy.ailybuds-pro", "slab", dict(stand=(14, -1, 30, 6, -8), seat=9, round=True, gloss=True, foil="#22242a", case=dict(made="front", size=(31.0, 24.5, 13.0), cut=(6.5, 0, 2.5), bar=False, lamp=(0, 15), finish="gloss"))),
    ("oppo.enco-buds", "oval", dict(stand=(14, -1, 30, 6, -8), seat=7, name="none", case=dict(made="front", size=(33.0, 19.0, 15.0), cut=(5.0, 17.0, 10.0), lamp=(0, 13), light="#58ff5a"))),
    ("oppo.enco-free2", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=10, steel=0.3, case=dict(made="front", size=(30.5, 24.5, 13.0), cut=(6.5, 0, 2.3), lamp=(0, 6), finish="gloss"))),
    ("soundpeats.air4-pro", "slab", dict(stand=(14, -1, 31, 6, -8), seat=10, round=True, gloss=True, foil="#a8704a", case=dict(made="front", size=(31.0, 23.0, 13.5), cut=(6.5, 14.0, 7.5), lamp=(0, 7), finish="gloss"))),
    ("samsung.galaxy-buds-plus", "egg", dict(stand=(14, -1, 30, 6, -8), seat=7, wing=None, case=dict(made="front", size=(35.0, 19.5, 13.5), cut=(5.0, 17.5, 11.0), lamp=(0, 9), light="#58ff5a", finish="gloss"))),
    ("samsung.galaxy-buds", "egg", dict(stand=(14, -1, 30, 6, -8), seat=7, wing=None, case=dict(made="front", size=(35.0, 19.5, 13.5), cut=(5.0, 17.5, 11.0), lamp=(0, 9), light="#58ff5a"))),
    ("sony.wf-1000xm6", "xm", dict(stand=(13, -1, 27, 6, -8), seat=7, case=dict(pill=(31.0, 22.0, 13.5, 1.6)))),
    ("realme.buds-air-5-pro", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=9, steel=0.4, case=dict(made="front", size=(32.5, 24.0, 14.0), cut=(6.5, 0, 2.7), name="realme", high=4.4, wide=13.5, at=-1.0, lamp=(0, 20), light="#58ff5a", lining="#17181a", finish="pearl"))),
    ("soundcore.liberty-5", "slab", dict(stand=(14, -1, 33, 6, -8), seat=12, gloss=True, case=dict(made=None))),
    ("oneplus.nord-buds-3r", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=10, steel=0.1, case=dict(made="front", size=(30.0, 24.5, 13.5), cut=(9.0, 22.0, 5.0), name="ONEPLUS", high=3.6, wide=18.5, weight=0.2, at=-2.0, lamp=(0, 19), light="#58ff5a"))),
    ("soundcore.r50i-nc", "slab", dict(stand=(14, -1, 31, 6, -8), seat=10, round=True, case=dict(made="slab", flat=(28.5, 25.5, 13.5, 1.0, 10.0, 4.5), rough=0.48))),
    ("edifier.w830nb", "disc", dict(yaw=-50, cups=(37, 42, 2.15), name="none", arm_=11.0)),
    ("1more.sonoflow", "disc", dict(yaw=-50, cups=(36, 41, 2.1), name="none", arm_=8.0)),
    ("qcy.h3-pro", "disc", dict(yaw=-50, cups=(37, 42, 2.15), name="none", arm_=10.5)),
    ("sony.wh-xb910n", "fork", dict(yaw=-46)),
    ("sony.wh-xb900n", "fork", dict(yaw=-46)),
    ("bowers-wilkins.pi8", "oval", dict(stand=(14, -1, 30, 6, -8), seat=7, name="none", case=dict(made="front", size=(32.5, 24.0, 14.5), cut=(8.0, 15.0, 9.0), lamp=(0, 9)))),
    ("bowers-wilkins.pi6", "oval", dict(stand=(14, -1, 30, 6, -8), seat=7, name="none", case=dict(made="front", size=(32.5, 24.0, 14.5), cut=(8.0, 15.0, 9.0), lamp=(0, 9)))),
    ("soundcore.p31i", "leaf", dict(stand=(14, -1, 31, 6, -8), seat=10, steel=0.1, case=dict(made="slab", flat=(29.5, 27.5, 13.0, 1.5, 13.0, 7.0), rough=0.42))),
    ("realme.buds-t01", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=9, steel=0.1, case=dict(made="front", size=(29.0, 23.5, 14.0), cut=(7.5, 19.0, 8.5), name="realme", high=4.2, wide=13.0, at=-1.5, lamp=(0, 17), light="#58ff5a", lining="#e9a92c"))),
    ("realme.buds-air-3s", "slab", dict(stand=(14, -1, 30, 6, -8), seat=8, gloss=True, case=dict(made="slab", flat=(32.5, 22.5, 14.0, 1.0, 11.0, 6.0), rough=0.16, lining="#8d9095"))),
    ("realme.buds-air-3-neo", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=9, steel=0.2, case=dict(made="front", size=(31.0, 24.5, 14.0), cut=(7.0, 0, 2.45), name="realme", high=4.2, wide=13.0, at=-1.5, lamp=(0, 18), light="#58ff5a", finish="pearl"))),
    ("oneplus.buds-pro-4", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=10, steel=0.7, case=dict(made="front", size=(32.5, 24.0, 13.0), cut=(6.5, 0, 2.4), name="ONEPLUS", high=3.4, wide=18.0, weight=0.2, at=0.5, lamp=(0, 13), finish="gloss"))),
    ("huawei.freebuds-se-4-anc", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=9, steel=0.1, case=dict(made="front", size=(30.5, 23.0, 13.5), cut=(6.5, 15.0, 7.5), lamp=(0, 18), light="#58ff5a", finish="gloss"))),
    ("nothing.headphone-a", "plate", dict(yaw=-50)),
    ("qcy.t13-anc-2", "slab", dict(stand=(14, -1, 30, 6, -8), seat=9, round=True, gloss=True, case=dict(made="slab", flat=(29.5, 29.5, 13.0, 2.0, 29.4, 7.0), rough=0.30))),
    ("oppo.enco-free3", "leaf", dict(stand=(14, -1, 30, 6, -8), seat=10, steel=0.1, case=dict(made="front", size=(31.5, 24.5, 13.0), cut=(7.5, 0, 2.3), name="oppo", high=3.4, wide=14.0, at=-1.0, lamp=(0, 13), finish="gloss"))),
    ("beats.solo-buds", "oval", dict(stand=(13, -1, 28, 6, -8), seat=7, name="b", high=6.0, wide=4.0, case=dict(made="front", size=(29.0, 17.0, 13.0), cut=(4.5, 0, 2.5), name="b", high=5.0, wide=3.4, at=-4.0, lamp=(0, 15)))),
    ("realme.buds-air8", "slab", dict(stand=(14, -1, 31, 6, -8), seat=10, round=True, gloss=True, case=dict(made="slab", flat=(31.5, 25.0, 13.0, 1.5, 12.0, 6.0), rough=0.30))),
    ("oneplus.buds-ace", "realme", dict(stand=(14, -1, 31, 7, -8), seat=11, case=dict(made="slab", flat=(35.0, 19.0, 14.0, 1.0, 18.9, 5.0), rough=0.44, name="ONEPLUS", high=3.6, wide=22.0))),
    ("sony.linkbuds-fit", "egg", dict(stand=(13, -1, 30, 6, -8), seat=6, wing=True, case=dict(made="xm", pill=(30.0, 21.0, 14.0, 5.0)))),
    ("noise.buds-vs104", "slab", dict(stand=(14, -1, 31, 6, -8), seat=10, round=True, case=dict(made="slab", flat=(29.0, 27.0, 14.0, 2.0, 18.0, 10.0), rough=0.30))),
    ("soundcore.life-p2-mini", "slab", dict(stand=(14, -1, 31, 6, -8), seat=10, round=True, gloss=True, case=dict(made="slab", flat=(31.0, 24.0, 14.5, 1.0, 23.5, 12.0), rough=0.44))),
    ("huawei.freebuds-pro-5", "slab", dict(stand=(14, -1, 29, 6, -8), seat=10, name="HUAWEI", gloss=True, case=dict(made="front", size=(32.0, 23.0, 12.0), cut=(7.0, 0, 2.4), lamp=(0, 5)))),
    ("jabra.elite-10", "oval", dict(stand=(14, -1, 30, 6, -8), seat=7, name="Jabra", high=2.7, wide=8.0, case=dict(made="front", size=(33.5, 22.0, 14.0), cut=(6.5, 18.0, 9.0), name="Jabra", high=4.6, wide=16.0, at=-3.0, lamp=(0, 17)))),
    ("soundcore.space-2", "xm", dict(yaw=-46, name="none")),
):
    its = more.pop("case", {})
    M[id].update(made=made, **more)
    if M[id]["case"]:
        M[id]["case"].update({"made": made} | its)


def looks(id):
    """(name, slug, model) for each colour; the slug of the first is empty, since it has the model's own file names."""
    if id not in COLOURS:
        return [(None, "", M[id])]
    out = []
    for i, (name, (body, changes)) in enumerate(COLOURS[id]):
        out.append((name, "" if i == 0 else "." + name.lower().replace(" & ", "-").replace(" ", "-"), repainted(M[id], body, changes)))
    return out
