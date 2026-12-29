# -*- coding: utf-8 -*-
"""R11.7.1: port of Assets/Scripts/FountainZone.cs (344-cell plaza disc) for the Python reference replay."""
CENTER_X, CENTER_Y, RADIUS = 31, 56, 10


def _in_disc(x, y):
    dx = x - CENTER_X if x > CENTER_X else (CENTER_X - (x + 1) if CENTER_X > x + 1 else 0)
    dy = y - CENTER_Y if y > CENTER_Y else (CENTER_Y - (y + 1) if CENTER_Y > y + 1 else 0)
    return dx * dx + dy * dy < RADIUS * RADIUS


_PLAZA = frozenset((x, y) for x in range(CENTER_X - RADIUS - 1, CENTER_X + RADIUS + 1)
                   for y in range(CENTER_Y - RADIUS - 1, CENTER_Y + RADIUS + 1) if _in_disc(x, y))


def is_plaza_cell(x, y):
    return (x, y) in _PLAZA


def is_adjacent_to_plaza(x, y):
    return (x - 1, y) in _PLAZA or (x + 1, y) in _PLAZA or (x, y - 1) in _PLAZA or (x, y + 1) in _PLAZA


def hits_plaza(x, y, w, h):
    for dx in range(w):
        for dy in range(h):
            if (x + dx, y + dy) in _PLAZA:
                return True
    return False
