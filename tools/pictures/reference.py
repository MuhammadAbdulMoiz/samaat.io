"""Distances the app must work out as well: every kind of step of sdf.py at a few points, for SolidTests in Samaat.App.Tests.

    python reference.py

Run it after a new kind of step, or a change to one.
"""
from pathlib import Path

import numpy as np

import sdf
from recipes import Steps

BALL, BOX = sdf.sphere((2, 1, -1), 6), sdf.box((0, 0, 0), (7, 4, 5), 1.2)
SHAPES = [
    BALL, BOX,
    sdf.ellipsoid((1, 0, 2), (8, 5, 6)), sdf.superbox((0, 1, 0), (8, 5, 6), 3.2),
    sdf.slab2((0, 0, 0), (8, 0, 6), 4, 3.4, 1.5), sdf.plate((0, 0, 1), (7, 0, 5), 2, 2.5, 0.6),
    sdf.capsule((-3, 0, 4), (2, 1, -7), 3, 2), sdf.capsule((-3, 0, 4), (2, 1, -7), 3), sdf.cylinder((-4, 0, 0), (5, 1, 2), 4, 0.8),
    sdf.torus((0, 0, 0), (0, 0.6, 0.8), 7, 1.5), sdf.path([(-6, 0, 0), (0, 3, 2), (6, 0, 5)], 1.4), sdf.path([(-6, 0, 0), (0, 3, 2), (6, 0, 5)], 1, [1, 2, 1.5]),
    sdf.half((0.6, 0, 0.8), 2), sdf.dome((-2, 0, 0), (0.6, 0.8, 0), 1.1, 0.9),
    sdf.strap([(-8, 0, 0), (-4, 0, 7), (4, 0, 7), (8, 0, 0)], 3, 1), sdf.earcup((0, 0, 0), 4, 7, 9, 1.5, 2.6), sdf.ink([[(-5, 0), (0, 6), (5, 0)], [(-3, 2), (3, 2)]], 1.2),
    sdf.union(BALL, BOX), sdf.blend(3, BALL, BOX), sdf.both(BALL, BOX), sdf.cut(BOX, BALL), sdf.soft_cut(1.2, BOX, BALL), sdf.soft_both(1.2, BOX, BALL),
    sdf.grow(BOX, 1.5), sdf.shell(BOX, 1), sdf.outside(BALL, 0.5), sdf.ribs(BOX, (0.8, 0, -0.6), 6.2, 0.75, (0, -3, 0), 6),
    sdf.move(BOX, (3, -2, 1)), sdf.turn(BOX, (1, 0.2, 0), 35, (0, 2, 1)), sdf.flip(BALL), sdf.squash(BALL, 0.7),
]
OUT = Path(__file__).resolve().parents[2] / "tests/Samaat.App.Tests/Data/shapes.txt"


def main():
    points = (np.random.default_rng(4).random((12, 3)) * 16 - 8).round(1).astype("f")
    steps = Steps()
    numbers = [steps.add(f) for f in SHAPES]
    kinds = {f.tree[0] for f in SHAPES}
    assert kinds == {k for k in vars(sdf) if hasattr(getattr(sdf, k), "makes_shape")}, "a kind of step without an example"
    lines = [*steps.lines, "points", *(" ".join(f"{v:g}" for v in p) for p in points), "distances"]
    lines += [" ".join([f"#{n}", *(f"{float(d):.4f}" for d in f(points))]) for n, f in zip(numbers, SHAPES)]
    OUT.parent.mkdir(exist_ok=True)
    OUT.write_text("\n".join(lines) + "\n", encoding="utf-8", newline="\n")


if __name__ == "__main__":
    main()
