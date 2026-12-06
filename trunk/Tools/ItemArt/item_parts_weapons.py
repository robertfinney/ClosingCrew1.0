"""LEV-65 weapons: the 26 new weapons (guns, launcher, flamethrower, bows, throwables, melee, crafted upgrades and the
merchant-only weapons), drawn in the gear frame of generate_item_parts: the grip (where the fist closes) at 0,0, the
weapon pointing up (-y). Guns follow shockrifle(): muzzle up, stock / butt below (+y). Their underside (pistol grip,
trigger guard, magazine, fore grip) is on the +x side, which the catalog's gearAngle (-75..-80) turns downwards, and
sights / scopes sit on the -x (top) side. Blade edges face +x like the fire axe. Colour blocks follow GameConfig.color.
The crafted upgrades are composed over the base drawings (fireaxe(), crowbar(), bat()) so they keep the same grip."""
import math
import generate_item_parts as g

# GameConfig.color of each weapon, as hex
COL = {
    "Pistol9mm": "#33333a", "SubmachineGun": "#26262b", "ScopedRifle": "#59472e", "Flamethrower": "#bf331a",
    "DoubleBarrelShotgun": "#664026", "CombatShotgun": "#1f1f24", "RocketLauncher": "#4d6138", "Crossbow": "#734d26",
    "CompositeBow": "#80522e", "ThrowingKnives": "#b3b8bf", "RottenAvocados": "#4d661f", "Katana": "#ccd1e0",
    "GreatAxe": "#99261a", "Morningstar": "#737380", "Warhammer": "#666673", "Axe": "#8c5933", "Glaive": "#b3b399",
    "Gladius": "#bfb38c", "SharpenedFireAxe": "#d9260d", "SharpenedCrowbar": "#b31f1f", "RazorBat": "#a67340",
    "BarbedWireBat": "#8c6640", "Chainsaw": "#e68c1a", "Machete": "#b3b8b3", "NailGun": "#f2bf1a", "HarpoonGun": "#406680",
}
GUNMETAL = "#3c3e46"
DARKSTEEL = "#4a4e58"
WOOD = "#5a3a20"
BRIGHT = "#f0e8da"   # honed / ground steel (A27: warm, was #e8eef4)

g.GEAR_BBOX.update({   # tight ink bboxes (measured), the upgrades also cover their base
    "Pistol9mm": (-37, -63, 21, 14),
    "SubmachineGun": (-34, -99, 38, 40),
    "ScopedRifle": (-40, -167, 23, 51),
    "Flamethrower": (-27, -157, 39, 31),
    "DoubleBarrelShotgun": (-25, -169, 23, 51),
    "CombatShotgun": (-26, -167, 23, 51),
    "RocketLauncher": (-37, -181, 30, 71),
    "Crossbow": (-56, -135, 50, 45),
    "CompositeBow": (-34, -86, 8, 86),
    "ThrowingKnives": (-24, -49, 24, 19),
    "RottenAvocados": (-29, -69, 29, 11),
    "Katana": (-19, -182, 19, 33),
    "GreatAxe": (-30, -201, 72, 29),
    "Morningstar": (-36, -158, 36, 17),
    "Warhammer": (-40, -175, 44, 19),
    "Axe": (-12, -143, 42, 15),
    "Glaive": (-21, -309, 45, 63),
    "Gladius": (-18, -119, 18, 37),
    "Machete": (-12, -143, 28, 32),
    "SharpenedFireAxe": (-17, -151, 55, 13),
    "SharpenedCrowbar": (-33, -155, 12, 10),
    "RazorBat": (-26, -151, 26, 15),
    "BarbedWireBat": (-18, -151, 18, 15),
    "Chainsaw": (-38, -179, 33, 18),
    "NailGun": (-34, -70, 33, 21),
    "HarpoonGun": (-27, -203, 24, 30),
})

# ------------------------------------------------------------------ helpers
def _r(x0, y0, x1, y1, fill, sw=g.SW):
    return g.P([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], fill, sw)

def _rim(x, y0, y1, col=g.RIM, w=4):   # A27: the warm rim is 4 units (was 3); the near-black guns lost their cold one
    return g.line(f"M{x},{y0} L{x},{y1}", w, 0.85, col)

def _lit(c, f=1.25):
    return g.shade(c, f)

def _glint(x, y, s=5):
    """A small white four-point star."""
    return g.P([(x, y - s), (x + s * 0.25, y - s * 0.25), (x + s, y), (x + s * 0.25, y + s * 0.25), (x, y + s),
                (x - s * 0.25, y + s * 0.25), (x - s, y), (x - s * 0.25, y - s * 0.25)], g.WHITE, 1.5)

def _trigger(x0, y0, x1, y1):
    """Trigger guard loop on the +x side between y0 (front) and y1 (back), from the receiver edge x0 out to x1."""
    return (g.line(f"M{x0},{y0} L{x1},{y0 + 3} L{x1},{y1 - 2} L{x0},{y1}", 3, 1)
            + g.line(f"M{x0},{(y0 + y1) / 2 + 2} L{x0 + (x1 - x0) * 0.55},{(y0 + y1) / 2 + 4}", 3, 1))

def _pgrip(x0, fill, top=-14, w=24, h=16, rake=8, sw=5):
    """Pistol grip hanging from the receiver edge x0 toward +x, raked back (+y)."""
    p = [(x0, top), (x0 + w, top + rake), (x0 + w, top + rake + h), (x0, top + h)]
    return g.P(p, fill, sw) + g.slab([(x0 + w * 0.55, top + rake * 0.55), (x0 + w, top + rake), (x0 + w, top + rake + h),
                                      (x0 + w * 0.55, top + h + rake * 0.55)], 0.3, False)

def _stock(fill, top=0, bot=44, x0=-14, x1=6, flare=18):
    """A rifle butt stock below the wrist: narrow at the wrist (y = top), flaring toward +x down to the butt."""
    p = [(x0, top), (x1, top), (x1 + flare, bot - 4), (x1 + flare, bot), (x0 - 2, bot), (x0, bot - 10)]
    o = g.P(p, fill)
    o += g.slab([(x1 - 4, top + 2), (x1, top), (x1 + flare, bot - 4), (x1 + flare, bot), (x1 + flare * 0.3, bot)], 0.35)
    o += _r(x0 - 2, bot - 2, x1 + flare, bot + 4, "#1a120c", 4)                              # butt plate
    o += _rim(x0 + 3, top + 4, bot - 8)
    return o

def _haft(y0, y1, fill=WOOD, w=4, sw=g.SW):
    o = _r(-w, y1, w, y0, fill, sw)
    o += g.slab([(w - 3, y1), (w, y1), (w, y0), (w - 3, y0)], 0.35, False)
    o += _rim(-w + 2, y0 - 6, y1 + 6, g.RIM, 2.5)
    return o

def _wrap(y0, y1, w, col="#2a1e16"):
    o = _r(-w, y1, w, y0, col, 4)
    for y in range(int(y1) + 5, int(y0), 6):
        o += g.line(f"M{-w},{y} L{w},{y - 3}", 2, 0.6, "#8a6a40")
    return o

# ------------------------------------------------------------------ guns (muzzle up, stock below, underside +x)
@g.item("Pistol9mm", "Weapon", icon_angle=40, world_angle=80)
def pistol9mm():
    c = COL["Pistol9mm"]
    o = _pgrip(-12, "#2a2a30", top=-14, w=26, h=16, rake=8)
    o += g.line("M-2,-11 L-2,6 M5,-9 L5,8", 2, 0.5, "#5a5a66")                             # grip texture
    o += _r(14, -7, 18, 11, "#18181c", 3.5)                                                  # magazine base
    o += _trigger(-12, -30, -2, -15)
    o += _r(-14, -54, -8, -4, "#2a2a30", 4.5)                                                # frame / dust cover
    o += _r(-30, -58, -13, 2, _lit(c), 5.5)                                                  # slide
    o += g.line("M-26,-4 L-26,-16 M-22,-4 L-22,-16 M-18,-4 L-18,-16", 2, 0.7)              # slide serrations
    o += _r(-26, -60, -18, -55, "#0c0c0e", 2.5)                                              # muzzle
    o += _r(-34, -52, -30, -47, "#2a2a30", 2.5)                                              # front sight
    o += g.slab([(-19, -58), (-13, -58), (-13, 2), (-19, 2)], 0.35, False)
    o += g.flat([(-28, -54), (-23, -54), (-23, -2), (-28, -2)], "#b4bed2")                  # D3: light top edge of the slide
    o += _rim(-27, -52, -2, g.WHITE, 2)
    return o, g.GEAR_BBOX["Pistol9mm"]

@g.item("SubmachineGun", "Weapon", icon_angle=42, world_angle=80)
def submachinegun():
    c = COL["SubmachineGun"]
    o = g.line("M-24,6 L-24,34 M-8,6 L-8,34", 5, 1) + g.line("M-24,6 L-24,34 M-8,6 L-8,34", 2, 1, "#5a5c66")   # wire stock
    o += _r(-28, 30, -4, 37, "#2a2a30", 4)                                                   # butt plate
    o += _pgrip(-8, "#2a2a30", top=-12, w=22, h=15, rake=7)
    o += _trigger(-8, -28, 2, -14)
    o += g.P([(-6, -48), (32, -44), (34, -32), (-6, -34)], "#2a2a30", 5)                     # stick magazine (+x)
    o += g.slab([(14, -46), (32, -44), (34, -32), (14, -34)], 0.3, False)
    o += _r(-30, -70, -2, 8, _lit(c, 1.3), 6)                                                # receiver
    o += _r(-26, -60, -14, -40, "#18181c", 3)                                                # ejection port
    o += _r(-21, -92, -11, -70, "#3a3c44", 4.5)                                              # barrel shroud
    o += g.line("M-16,-86 L-16,-74", 2, 0.8)
    o += _r(-20, -96, -12, -90, "#0c0c0e", 2.5)                                              # muzzle
    o += g.slab([(-12, -70), (-2, -70), (-2, 8), (-12, 8)], 0.35, False)
    o += _rim(-27, -66, 4)
    return o, g.GEAR_BBOX["SubmachineGun"]

@g.item("ScopedRifle", "Weapon", icon_angle=42, world_angle=82)
def scopedrifle():
    c = COL["ScopedRifle"]
    o = _stock(c, top=-4, bot=44, x0=-14, x1=4, flare=14)
    o += _trigger(4, -26, 13, -8)
    o += g.P([(-18, -110), (0, -110), (2, -26), (6, -4), (-14, -4), (-18, -26)], c)        # forend + wrist (wood)
    o += g.slab([(-6, -108), (-2, -110), (2, -26), (6, -4), (-2, -4)], 0.35)
    o += _rim(-12, -104, -10)
    o += _r(-18, -44, -4, -20, GUNMETAL, 4.5)                                                 # receiver
    o += g.P([(-4, -36), (6, -34), (8, -28), (2, -28)], DARKSTEEL, 3)                         # bolt handle
    o += g.dot(8, -31, 3.4, g.INK) + g.dot(8, -31, 2, "#8a8e98")
    o += _r(-12, -160, -6, -108, GUNMETAL, 4)                                                 # barrel
    o += _r(-13, -164, -5, -158, "#18181c", 2.5)
    # scope on the -x (top) side: mounts, tube, bells
    o += _r(-26, -82, -16, -76, DARKSTEEL, 3) + _r(-26, -36, -16, -30, DARKSTEEL, 3)
    o += _r(-34, -88, -24, -24, "#2a2c32", 4.5)
    o += g.P([(-36, -104), (-22, -104), (-24, -86), (-34, -86)], "#2a2c32", 4.5)              # objective bell
    o += g.P([(-35, -26), (-23, -26), (-22, -12), (-36, -12)], "#2a2c32", 4.5)                # eyepiece
    o += _r(-35, -106, -23, -102, "#c8a86a", 2.5)                                             # lens: a brass glint (A26, was ice blue)
    o += _r(-26, -60, -18, -52, "#2a2c32", 3)                                                 # turret
    o += g.line("M-31,-84 L-31,-30", 4, 0.8, g.RIM)
    return o, g.GEAR_BBOX["ScopedRifle"]

@g.item("Flamethrower", "Weapon", icon_angle=40, world_angle=80)
def flamethrower():
    c = COL["Flamethrower"]
    o = _pgrip(-6, "#2a2a30", top=-10, w=32, h=14, rake=6)                                    # A25: long enough to show below the fist
    o += _trigger(-6, -24, 2, -10)
    o += g.line("M24,-6 Q36,10 18,22 Q0,28 -12,18", 7, 1) + g.line("M24,-6 Q36,10 18,22 Q0,28 -12,18", 3, 1, "#3a3a40")   # hose
    o += _r(-18, -100, -6, 20, "#3a3c44", 5.5)                                                 # wand
    o += _r(-20, 14, -4, 26, "#2a2a30", 4)                                                     # rear cap
    # fuel tank on the +x (under) side
    o += g.path("M2,-82 Q2,-90 18,-90 Q34,-90 34,-82 L34,-20 Q34,-12 18,-12 Q2,-12 2,-20 Z", c)
    o += g.slab([(22, -88), (30, -88), (34, -82), (34, -20), (30, -14), (22, -13)], 0.35)
    o += _r(0, -66, 36, -60, "#2a2a30", 3.5) + _r(0, -40, 36, -34, "#2a2a30", 3.5)              # straps
    o += _r(14, -96, 22, -89, "#8a8e98", 3)                                                      # filler cap
    o += g.line("M8,-82 L8,-22", 3, 0.85, g.RIM) + g.line("M12,-80 L12,-70", 2.5, 0.9, "#ffffff")
    o += g.P([(-6, -60), (2, -58), (2, -50), (-6, -48)], "#2a2a30", 3)                         # tank feed
    # nozzle + pilot flame
    o += g.P([(-20, -100), (-4, -100), (-2, -122), (-22, -122)], DARKSTEEL, 5)
    o += _r(-24, -128, 0, -121, "#2a2a30", 4)
    o += g.path("M-20,-130 Q-24,-140 -16,-150 Q-14,-142 -10,-144 Q-6,-150 -4,-154 Q0,-142 -4,-130 Z", "#f07a1a", 3)
    o += g.path("M-16,-131 Q-16,-138 -12,-142 Q-10,-136 -8,-131 Z", "#ffd23a", 2)
    o += g.dot(-12, -131, 2.4, "#ffd23a")                                                       # pilot light (A26, was blue)
    o += _rim(-15, -96, 12)
    return o, g.GEAR_BBOX["Flamethrower"]

@g.item("DoubleBarrelShotgun", "Weapon", icon_angle=42, world_angle=82)
def doublebarrelshotgun():
    c = COL["DoubleBarrelShotgun"]
    o = _stock(c, top=-2, bot=44, x0=-14, x1=4, flare=14)
    o += _trigger(4, -24, 13, -6)
    o += _r(-18, -38, 2, -2, "#6a6c74", 5)                                                     # receiver (light steel)
    o += g.line("M-14,-30 L-2,-14", 2, 0.6)                                                     # engraving
    o += _r(-21, -160, -9, -36, GUNMETAL, 5) + _r(-9, -160, 3, -36, GUNMETAL, 5)               # side-by-side barrels
    o += g.line("M-17,-150 L-17,-44", 4, 0.85, g.RIM)
    o += g.P([(-20, -104), (4, -104), (6, -40), (-20, -40)], c)                                 # wooden forend
    o += g.slab([(-4, -104), (4, -104), (6, -40), (-4, -40)], 0.35)
    o += _rim(-16, -98, -46)
    o += g.ell(-15, -161, 5, 2.4, "#0c0c0e", 2.5) + g.ell(-3, -161, 5, 2.4, "#0c0c0e", 2.5)    # muzzles
    o += g.dot(-15, -166, 2, "#c8c0b0")                                                         # bead
    return o, g.GEAR_BBOX["DoubleBarrelShotgun"]

@g.item("CombatShotgun", "Weapon", icon_angle=42, world_angle=82)
def combatshotgun():
    c = COL["CombatShotgun"]
    body = _lit(c, 1.18)
    o = _stock(body, top=-2, bot=44, x0=-14, x1=4, flare=14)
    o += _trigger(4, -24, 13, -6)
    o += _r(-18, -44, 4, -2, body, 6)                                                           # receiver
    o += _r(-14, -36, -6, -22, "#0c0c0e", 2.5)                                                  # ejection port
    o += _r(-18, -160, -8, -44, "#2c2e34", 4.5)                                                 # barrel
    o += _r(-8, -138, 2, -44, "#26282e", 4.5)                                                   # magazine tube
    o += _r(-19, -164, -7, -158, "#0c0c0e", 2.5)
    o += g.P([(-22, -118), (6, -118), (6, -72), (-22, -72)], "#34363e", 5.5)                    # pump forend
    for y in (-110, -102, -94, -86, -78):
        o += g.line(f"M-20,{y} L4,{y}", 2.5, 0.9)
    o += g.slab([(0, -118), (6, -118), (6, -72), (0, -72)], 0.35, False)
    o += _r(-16, -70, -10, -58, "#3a3c44", 3)                                                   # rail block
    o += g.line("M-15,-156 L-15,-122 M-19,-112 L-19,-78", 4, 0.85, g.RIM) + _rim(-15, -40, -6)
    return o, g.GEAR_BBOX["CombatShotgun"]

@g.item("RocketLauncher", "Weapon", icon_angle=42, world_angle=82)
def rocketlauncher():
    c = COL["RocketLauncher"]
    o = _pgrip(4, "#2a2a22", top=-12, w=20, h=16, rake=6)
    o += _trigger(4, -28, 12, -12)
    o += g.P([(4, -86), (24, -82), (26, -70), (4, -72)], "#2a2a22", 5)                        # fore grip
    o += g.P([(-26, 50), (6, 50), (10, 66), (-30, 66)], _lit(c, 0.75))                         # rear venturi
    o += _r(-24, -130, 4, 54, c)                                                               # the tube
    o += g.slab([(-4, -128), (4, -128), (4, 52), (-4, 52)], 0.35)
    o += _r(-26, -100, 6, -92, _lit(c, 0.72), 4) + _r(-26, 20, 6, 28, _lit(c, 0.72), 4)        # bands
    o += g.P([(-24, -60), (-34, -58), (-34, -38), (-24, -38)], "#2a2a22", 4)                    # sight block (top)
    o += _r(-35, -56, -31, -50, "#e8c23a", 2)
    o += _rim(-20, -124, 46)
    # warhead in the muzzle
    o += g.P([(-26, -130), (6, -130), (2, -136), (-22, -136)], _lit(c, 0.72), 4)
    o += g.path("M-20,-136 L-24,-150 Q-22,-166 -10,-176 Q2,-166 4,-150 L0,-136 Z", "#8a7a4a")
    o += g.line("M-22,-150 L2,-150", 3, 1) + g.line("M-18,-152 Q-18,-162 -12,-168", 2.5, 0.85, g.RIM)
    o += g.slab([(-6, -170), (2, -162), (4, -150), (0, -136), (-6, -136)], 0.3, False)
    return o, g.GEAR_BBOX["RocketLauncher"]

@g.item("Crossbow", "Weapon", icon_angle=40, world_angle=80)
def crossbow():
    c = COL["Crossbow"]
    o = _trigger(2, -20, 10, -4)
    o += g.P([(-14, -104), (2, -104), (4, -8), (10, 36), (-8, 40), (-14, 10)], c)              # stock
    o += g.slab([(-4, -102), (2, -104), (4, -8), (10, 36), (2, 38)], 0.35)
    o += _rim(-10, -98, 20)
    o += g.line("M-52,-108 L-6,-62 L40,-108", 2.5, 1, "#e8dcc0")                               # string drawn to the nut
    o += g.path("M-52,-104 Q-50,-120 -8,-118 Q36,-120 46,-104 L40,-100 Q32,-110 -6,-110 Q-44,-110 -46,-100 Z", "#5a4a3a", 5)   # prod
    o += _r(-14, -124, 2, -102, "#3a3c44", 4.5)                                                # prod block
    o += g.path("M-14,-124 Q-6,-134 2,-124", "none", 4)                                         # stirrup
    o += _r(-9, -114, -3, -60, "#d8c8a0", 3)                                                    # bolt shaft
    o += g.P([(-11, -114), (-6, -130), (-1, -114)], "#9aa0aa", 3)                               # bolt head
    o += g.P([(-12, -66), (-6, -58), (0, -66), (-6, -62)], "#c8281e", 2.5)                       # fletching
    o += _r(-14, -64, 2, -56, "#3a3c44", 3.5)                                                    # nut
    return o, g.GEAR_BBOX["Crossbow"]

@g.item("CompositeBow", "Weapon", icon_angle=-30, world_angle=80)
def compositebow():
    c = COL["CompositeBow"]
    o = g.line("M-22,-74 L-22,74", 2.5, 1, "#e8dcc0")                                          # string (archer side)
    for s in (-1, 1):   # limbs: from the handle back toward the archer, tips recurving forward
        o += g.path(f"M-2,{s * 10} Q-6,{s * 50} -22,{s * 66} Q-20,{s * 74} -12,{s * 80} L-16,{s * 82} Q-28,{s * 74} -30,{s * 66} "
                    f"Q-16,{s * 48} -12,{s * 10} Z", c, 5.5)
        o += g.path(f"M-22,{s * 66} Q-20,{s * 74} -12,{s * 80} L-16,{s * 82} Q-28,{s * 74} -30,{s * 66} Z", "#e8dcc0", 4)   # horn tip
        o += g.line(f"M-9,{s * 18} Q-12,{s * 46} -24,{s * 60}", 2.5, 0.8, "#c89058")              # sinew backing
    o += g.P([(-14, -14), (2, -14), (4, 14), (-12, 14)], "#3a2a1a", 5)                          # wrapped handle
    o += g.line("M-12,-6 L2,-8 M-12,2 L3,0 M-12,10 L3,8", 2, 0.7, "#8a6a40")
    o += g.P([(2, -18), (6, -14), (4, -10)], "#e8dcc0", 2)                                      # arrow rest
    return o, g.GEAR_BBOX["CompositeBow"]

# ------------------------------------------------------------------ throwables (small, like the firebomb)
def _knife(ang, length=46):
    """One throwing knife, ring pommel at the grip, rotated by ang degrees about 0,0."""
    c = COL["ThrowingKnives"]
    k = g.P([(-4, 8), (4, 8), (4, -12), (-4, -12)], "#24242a", 3.5)                             # cord-wrapped handle
    k += g.line("M-4,-1 L4,-3 M-4,-7 L4,-9", 1.6, 0.8, "#7a7a86")
    k += g.path("M-5,12 A5,5 0 1 0 5,12 A5,5 0 1 0 -5,12 Z", "none", 4)                      # ring pommel (R7: in the A23 contour)
    k += g.P([(-5, -12), (5, -12), (6, -length + 16), (0, -length), (-5, -length + 18)], c, 4)
    k += g.slab([(1, -12), (5, -12), (6, -length + 16), (0, -length), (1, -length + 8)], 0.3, False)
    k += g.line(f"M-2,-16 L-2,{-length + 18}", 2, 0.9, "#ffffff")
    return f'<g transform="rotate({ang})">{k}</g>'

@g.item("ThrowingKnives", "Weapon", icon_angle=10, world_angle=8)
def throwingknives():
    o = _knife(-26) + _knife(26) + _knife(0)
    o += g.P([(-8, -2), (8, -2), (8, 6), (-8, 6)], "#8a2a1a", 3.5)                              # binding strap
    return o, g.GEAR_BBOX["ThrowingKnives"]

@g.item("RottenAvocados", "Weapon", icon_angle=-15, world_angle=0)
def rottenavocados():
    c = COL["RottenAvocados"]
    o = g.path("M0,6 Q-24,6 -24,-18 Q-24,-34 -12,-44 Q-10,-58 0,-60 Q10,-58 12,-44 Q24,-34 24,-18 Q24,6 0,6 Z", c)
    o += g.slab([(8, -50), (12, -44), (24, -30), (24, -18), (18, -2), (6, 4), (14, -20)], 0.35)
    o += g.path("M-18,-12 Q-12,-24 -4,-16 Q-6,-4 -16,-4 Z", "#4a2a2e", 0, 'opacity="0.9"')       # bruises
    o += g.path("M6,-38 Q14,-40 14,-30 Q8,-26 4,-32 Z", "#4a2a2e", 0, 'opacity="0.85"')
    o += g.path("M-6,-6 Q4,-12 10,-4 Q4,2 -4,0 Z", "#3a2226", 0, 'opacity="0.8"')
    o += g.path("M-4,-48 L2,-40 L-2,-32 L4,-24", "none", 3)                                     # split skin
    o += g.path("M-4,-44 Q4,-42 8,-32 Q11,-22 14,-14 Q17,-6 14,0 Q10,-4 9,-12 Q5,-22 0,-28 Q-6,-38 -4,-44 Z", "#b8c83a", 3.5)   # ooze
    o += g.dot(14, 6, 3, "#b8c83a")
    o += g.line("M-1,-37 Q4,-32 6,-26", 2, 0.9, "#f0f4a0")
    o += g.P([(-2, -60), (2, -60), (3, -66), (-1, -66)], "#3a2a1a", 2.5)                         # stem
    o += g.line("M-19,-30 Q-20,-14 -16,-2", 3, 0.85, g.RIM)
    for x, y in ((-12, -30), (-16, -22), (8, -14), (-8, -40)):
        o += g.dot(x, y, 1.4, "#2a3a10")
    return o, g.GEAR_BBOX["RottenAvocados"]

# ------------------------------------------------------------------ melee (blade edge on +x)
@g.item("Katana", "Weapon", icon_angle=40, world_angle=80)
def katana():
    # A27: warm steel (GameConfig's #CCD1E0 read cold blue-grey), a solid steel-shadow flat, a warm hamon
    o = g.path("M-5,-28 L5,-28 Q10,-110 2,-162 Q-4,-172 -14,-178 Q-10,-160 -12,-110 Q-10,-60 -5,-28 Z", g.STEEL_LIT, 5.5)   # blade
    o += g.path("M1,-30 L5,-28 Q10,-110 2,-162 Q-2,-168 -6,-172 Q2,-140 1,-30 Z", g.STEEL_SHADOW, 0, 'opacity="0.9"')
    o += g.line("M-7,-40 Q-6,-100 -8,-150", 2.5, 0.9, "#ffffff")                                  # shine
    o += g.line("M-2,-36 Q2,-110 -4,-160", 1.6, 0.7, "#8a8070")                                   # hamon
    o += g.line("M-9,-44 Q-8,-100 -10,-146", 4, 0.85, g.RIM)                                      # warm rim
    o += g.ell(0, -25, 15, 5, "#2a2620", 5) + g.line("M-11,-26 L11,-26", 1.6, 0.8, "#c8a23a")      # tsuba
    o += g.P([(-5, -20), (5, -20), (5, 24), (-5, 24)], "#1e1a2a", 4.5)                             # tsuka
    for y in range(-16, 22, 7):
        o += g.P([(0, y - 3), (4, y), (0, y + 3), (-4, y)], "#e8e2d0", 1.2)                         # wrap diamonds
    o += _r(-6, 24, 6, 30, "#c8a23a", 3.5)                                                          # kashira
    return o, g.GEAR_BBOX["Katana"]

@g.item("GreatAxe", "Weapon", icon_angle=38, world_angle=80)
def greataxe():
    c = COL["GreatAxe"]
    o = _haft(22, -178, WOOD, 5)
    o += _wrap(18, -18, 6, "#4a1410")
    o += _r(-7, 18, 7, 26, DARKSTEEL, 3.5)                                                          # pommel cap
    o += g.path("M4,-182 Q30,-176 50,-196 Q70,-160 64,-124 Q50,-114 30,-130 Q18,-126 4,-128 Z", c)  # crescent head
    o += g.path("M50,-196 Q70,-160 64,-124 L56,-130 Q62,-160 46,-188 Z", "#c8ccd4", 4)               # steel edge
    o += g.line("M58,-176 L62,-146", 2, 0.9, "#ffffff")
    o += g.slab([(6, -150), (30, -140), (50, -128), (64, -124), (50, -114), (30, -130), (4, -128)], 0.32, False)
    o += g.P([(-4, -174), (-26, -158), (-4, -144)], DARKSTEEL, 5)                                    # back spike
    o += _r(-7, -186, 7, -122, "#3a3c44", 5)                                                         # socket
    o += g.P([(-5, -186), (0, -198), (5, -186)], DARKSTEEL, 4)                                       # top spike
    o += g.line("M18,-170 Q32,-166 44,-180", 2.5, 0.85, g.RIM)
    return o, g.GEAR_BBOX["GreatAxe"]

@g.item("Morningstar", "Weapon", icon_angle=35, world_angle=80)
def morningstar():
    c = COL["Morningstar"]
    o = _haft(12, -96, WOOD, 5)
    o += _wrap(10, -16, 6)
    o += _r(-7, -104, 7, -90, "#3a3c44", 4.5)                                                        # collar
    cy, r = -122, 20
    for i in range(8):
        a = math.radians(i * 45 + 22.5)
        ca, sa = math.cos(a), math.sin(a)
        o += g.P([(ca * (r - 2) - sa * 6, cy + sa * (r - 2) + ca * 6), (ca * (r + 15), cy + sa * (r + 15)),
                  (ca * (r - 2) + sa * 6, cy + sa * (r - 2) - ca * 6)], "#9a9ea8", 4)
    o += g.ell(0, cy, r, r, c)
    o += g.slab([(6, cy - 18), (14, cy - 14), (20, cy), (14, cy + 14), (4, cy + 19), (10, cy)], 0.35)
    o += g.dot(-8, cy - 8, 3.5, "#c8ccd4") + g.line(f"M-15,{cy - 6} Q-14,{cy + 8} -6,{cy + 14}", 2.5, 0.85, g.RIM)
    return o, g.GEAR_BBOX["Morningstar"]

@g.item("Warhammer", "Weapon", icon_angle=38, world_angle=80)
def warhammer():
    c = COL["Warhammer"]
    o = _haft(14, -136, WOOD, 5)
    o += _wrap(12, -22, 6)
    o += g.P([(-6, -136), (-36, -146), (-6, -158)], _lit(c, 0.85), 5)                               # back spike
    o += g.P([(-3, -158), (0, -172), (3, -158)], _lit(c, 0.85), 4)                                  # top spike
    o += g.P([(-9, -162), (12, -166), (38, -164), (38, -128), (12, -126), (-9, -130)], c)           # head
    o += _r(30, -168, 40, -124, "#8a8e98", 5)                                                        # striking face
    o += g.slab([(12, -140), (38, -140), (38, -128), (12, -126)], 0.35, False)
    o += g.line("M-4,-158 L32,-160", 2.5, 0.85, g.RIM) + g.line("M35,-162 L35,-150", 2, 0.9, "#ffffff")
    return o, g.GEAR_BBOX["Warhammer"]

@g.item("Axe", "Weapon", icon_angle=38, world_angle=80)
def axe():
    c = COL["Axe"]
    o = g.path("M-5,10 Q-8,-50 -5,-128 L5,-128 Q4,-50 6,10 Z", c)                                    # curved wood handle
    o += g.path("M2,10 Q1,-50 2,-128 L5,-128 Q4,-50 6,10 Z", "#000", 0, 'opacity="0.3"')
    o += g.line("M-3,4 Q-5,-50 -3,-120", 2.5, 0.85, g.RIM) + g.line("M0,-30 L-1,-60", 2, 0.5)
    o += g.path("M4,-134 L20,-130 Q30,-136 36,-138 Q38,-112 32,-92 Q26,-98 18,-104 L4,-108 Z", "#7a7f8a")   # bearded head
    o += g.path("M36,-138 Q38,-112 32,-92 L27,-98 Q32,-116 30,-134 Z", "#c8ccd4", 3.5)              # edge
    o += g.slab([(6, -114), (18, -110), (26, -102), (32, -92), (18, -104), (4, -108)], 0.35, False)
    o += _r(-8, -136, 4, -106, "#5a5e68", 4.5)                                                        # eye / poll
    o += g.line("M33,-132 L34,-114", 2, 0.9, "#ffffff")
    return o, g.GEAR_BBOX["Axe"]

@g.item("Glaive", "Weapon", icon_angle=42, world_angle=84)
def glaive():
    c = COL["Glaive"]
    o = _haft(58, -206, "#4a2e1a", 5)
    o += _r(-6, 50, 6, 60, DARKSTEEL, 3.5)                                                           # butt cap
    o += _wrap(12, -14, 6, "#2a1e16")
    o += g.path("M-6,-206 Q-12,-252 -4,-304 Q32,-270 40,-228 Q34,-208 6,-204 Z", c)                  # curved blade
    o += g.path("M-4,-304 Q32,-270 40,-228 L32,-228 Q26,-262 -4,-292 Z", "#e8eae0", 3.5)
    o += g.slab([(2, -230), (20, -234), (40, -228), (34, -210), (6, -204)], 0.35, False)
    o += g.P([(-6, -220), (-18, -232), (-6, -236)], DARKSTEEL, 4)                                    # back hook
    o += _r(-7, -212, 7, -196, "#3a3c44", 4.5)                                                       # langet collar
    o += g.line("M-5,-216 Q-7,-250 -2,-286", 2.5, 0.85, g.RIM) + g.line("M30,-254 L34,-236", 2, 0.9, "#ffffff")
    return o, g.GEAR_BBOX["Glaive"]

@g.item("Gladius", "Weapon", icon_angle=40, world_angle=80)
def gladius():
    c = COL["Gladius"]
    o = g.P([(-7, -14), (7, -14), (9, -60), (8, -96), (0, -114), (-8, -96), (-9, -60)], g.shade(c, 1.15))   # leaf blade
    o += g.P([(1, -14), (7, -14), (9, -60), (8, -96), (0, -114), (1, -60)], "#000", 0, 'opacity="0.28"')
    o += g.line("M0,-18 L0,-104", 2, 0.7, "#6a6450") + g.line("M-5,-24 L-6,-90", 2.5, 0.9, "#ffffff")
    o += g.P([(-14, -18), (14, -18), (12, -8), (-12, -8)], c, 5)                                      # guard
    o += _r(-5, -8, 5, 22, "#4a3424", 4.5)                                                            # ribbed grip (A25: +8 to show past the fist)
    o += g.line("M-5,-2 L5,-2 M-5,4 L5,4 M-5,10 L5,10 M-5,16 L5,16", 2, 0.8)
    o += g.ell(0, 27, 10, 6, c, 5)                                                                    # pommel
    o += g.line("M-12,-16 L-10,-10", 2.5, 0.85, g.RIM)
    return o, g.GEAR_BBOX["Gladius"]

@g.item("Machete", "Weapon", icon_angle=40, world_angle=80)
def machete():
    c = COL["Machete"]
    o = g.path("M-7,-10 L6,-10 Q14,-60 22,-112 Q24,-130 14,-138 L4,-128 Q-6,-70 -7,-10 Z", c)       # wide blade
    o += g.path("M14,-138 Q24,-130 22,-112 Q14,-60 6,-10 L2,-10 Q10,-60 16,-112 Q18,-126 12,-134 Z", BRIGHT, 3)   # edge bevel
    o += g.slab([(6, -10), (10, -40), (16, -80), (8, -60), (2, -10)], 0.3, False)
    o += g.line("M-3,-16 Q0,-70 6,-122", 2.5, 0.85, g.RIM)
    o += g.P([(-8, -12), (8, -12), (7, 28), (-6, 28)], "#18181c", 5)                                  # black handle (A25: +8 to show past the fist)
    o += g.dot(0, 0, 2, "#8a8e98") + g.dot(0, 16, 2, "#8a8e98")
    return o, g.GEAR_BBOX["Machete"]

# ------------------------------------------------------------------ crafted upgrades (over the base drawings)
@g.item("SharpenedFireAxe", "Weapon", icon_angle=35, world_angle=80)
def sharpenedfireaxe():
    o, _ = g.fireaxe()
    o += g.P([(34, -144), (46, -148), (51, -104), (38, -108), (42, -126)], BRIGHT, 4)               # honed bevel
    o += g.line("M44,-144 L48,-108", 2, 1, "#9aa8b8")
    o += _glint(46, -136, 7) + _glint(44, -110, 4.5)
    return o, g.GEAR_BBOX["SharpenedFireAxe"]

@g.item("SharpenedCrowbar", "Weapon", icon_angle=40, world_angle=82)
def sharpenedcrowbar():
    # Gear Revision D7a: it read as a red blade, not a Crowbar. It keeps the Crowbar's grey shaft, red grip and J-hook
    # and shows the upgrade as bright ground bevels on the hook's tip and on the flat end, like the SharpenedFireAxe.
    o, _ = g.crowbar()
    o += g.P([(-4, -131), (-8.5, -147), (-21, -145.5), (-28, -151), (-19.5, -140.5), (-10, -142), (-7, -131)], BRIGHT, 3)   # ground bevel up the hook
    o += g.line("M-8,-144 L-24,-148", 1.6, 1, "#9aa8b8")
    o += g.P([(-5.5, 3), (5.5, 3), (4, 8), (-4, 8)], BRIGHT, 2.5)                                    # ground flat end
    o += _glint(-24, -147, 6) + _glint(-1, 5, 3.5)
    return o, g.GEAR_BBOX["SharpenedCrowbar"]

@g.item("RazorBat", "Weapon", icon_angle=40, world_angle=82)
def razorbat():
    o, _ = g.bat()
    for y, s in ((-130, 1), (-118, -1), (-100, 1), (-88, -1), (-70, 1)):   # blades sticking out of the barrel
        x = 9 * s   # LEV-89: blades 14 x 17 (were 10 x 14) so the icon keeps margin over its 7 % colour floor
        o += g.P([(x - 4 * s, y + 8), (x + 14 * s, y + 4), (x + 16 * s, y - 3), (x - 4 * s, y - 6)], "#c8ccd4", 3)
        o += g.line(f"M{x + 2 * s},{y + 4} L{x + 12 * s},{y + 2}", 1.4, 0.9, "#ffffff")
    for y in (-124, -94, -64):                                                  # grey tape bands (LEV-89: 14 wide, were 8-11)
        o += g.P([(-10, y + 10), (10, y + 7), (10, y - 7), (-10, y - 4)], "#a8a8a2", 4)
        o += g.line(f"M-8,{y + 2} L8,{y - 1}", 1.6, 0.6, "#d8d8d0")
    o += g.P([(-6, 11), (6, 11), (6, -8), (-6, -8)], "#9a9a96", 3.5)                                 # LEV-89: taped grip
    o += g.line("M-6,5 L6,2 M-6,-1 L6,-4", 1.6, 0.6)
    return o, g.GEAR_BBOX["RazorBat"]

@g.item("BarbedWireBat", "Weapon", icon_angle=40, world_angle=82)
def barbedwirebat():
    o, _ = g.bat()
    ys = list(range(-138, -56, 11))
    for y in ys:                                                                                      # spiral wire
        o += g.line(f"M-10,{y + 6} L10,{y - 4}", 4.5, 1) + g.line(f"M-10,{y + 6} L10,{y - 4}", 1.8, 1, "#8a8680")
    for i, y in enumerate(ys):                                                                        # barbs at the edges
        x = 11 if i % 2 else -11
        o += g.line(f"M{x - 4},{y - 4} L{x + 4},{y + 4} M{x - 4},{y + 4} L{x + 4},{y - 4}", 2.5, 1)
    return o, g.GEAR_BBOX["BarbedWireBat"]

# ------------------------------------------------------------------ merchant-only
@g.item("Chainsaw", "Weapon", icon_angle=40, world_angle=80)
def chainsaw():
    c = COL["Chainsaw"]
    o = g.path("M-12,-60 Q-14,-168 0,-174 Q14,-168 12,-60 Z", "#8a8e98")                                # guide bar
    for y in range(-160, -64, 10):                                                                    # chain teeth
        o += g.P([(13, y), (18, y - 3), (13, y - 6)], "#3a3c44", 1.6) + g.P([(-13, y), (-18, y - 3), (-13, y - 6)], "#3a3c44", 1.6)
    o += g.line("M-3,-150 L-3,-70", 2, 0.8, "#ffffff")
    o += g.P([(-14, 14), (14, 14), (14, -8), (-14, -8)], "#2a2a30", 5)                                # rear handle
    o += g.P([(-6, 8), (6, 8), (6, -4), (-6, -4)], "#0c0c0e", 2.5)
    o += g.path("M-24,-10 L24,-10 L28,-56 L10,-66 L-14,-66 L-26,-50 Z", c)                            # motor housing
    o += g.slab([(10, -60), (26, -54), (24, -10), (12, -10)], 0.35)
    o += g.P([(-20, -40), (-6, -40), (-6, -20), (-20, -20)], "#2a2a30", 4)                            # pull starter
    o += g.dot(-13, -30, 3, "#8a8e98")
    o += g.line("M-30,-28 Q-36,-62 -10,-72 Q10,-76 22,-68", 6, 1) + g.line("M-30,-28 Q-36,-62 -10,-72 Q10,-76 22,-68", 2.5, 1, "#3a3a40")   # wrap handle
    o += _rim(-22, -48, -14)
    return o, g.GEAR_BBOX["Chainsaw"]

@g.item("NailGun", "Weapon", icon_angle=40, world_angle=80)
def nailgun():
    c = COL["NailGun"]
    o = g.P([(-10, -16), (18, -8), (22, 12), (-6, 2)], c, 6)                                          # yellow grip
    o += g.P([(4, -10), (16, -6), (18, 8), (6, 4)], "#2a2a30", 3)                                     # rubber
    o += g.P([(18, 4), (28, 8), (28, 18), (18, 14)], "#8a8e98", 3.5)                                  # air fitting
    o += _trigger(-10, -30, -2, -16)
    o += g.P([(-12, -58), (2, -52), (30, -6), (22, -2), (0, -44), (-10, -46)], "#b8bcc4", 3.5)           # nail strip
    for i in range(4):
        t = i / 3
        x, y = 4 + 18 * t, -44 + 34 * t
        o += g.line(f"M{x - 2},{y + 2} L{x + 3},{y - 3}", 1.6, 0.7)
    o += _r(-30, -56, -10, 6, c, 6)                                                                   # body
    o += g.slab([(-16, -54), (-10, -56), (-10, 6), (-16, 6)], 0.35, False)
    o += _r(-26, -50, -14, -40, "#2a2a30", 3)                                                          # label block
    o += g.P([(-28, -56), (-12, -56), (-14, -66), (-26, -66)], "#18181c", 4.5)                         # nose
    o += _rim(-26, -36, 0)
    return o, g.GEAR_BBOX["NailGun"]

@g.item("HarpoonGun", "Weapon", icon_angle=42, world_angle=82)
def harpoongun():
    c = COL["HarpoonGun"]
    o = _pgrip(0, "#24282e", top=-12, w=20, h=16, rake=7)
    o += _trigger(0, -26, 8, -12)
    o += g.P([(-10, -8), (6, -8), (6, 20), (-2, 26), (-10, 20)], "#24282e", 5)                         # butt
    o += _r(-10, -150, 4, -8, c, 6)                                                                    # barrel
    o += g.slab([(-1, -148), (4, -148), (4, -8), (-1, -8)], 0.35, False)
    o += _r(-14, -156, 8, -146, "#24282e", 4.5)                                                        # muzzle block
    o += g.line("M-14,-150 L-20,-110 M8,-150 L14,-110", 5, 1) + g.line("M-14,-150 L-20,-110 M8,-150 L14,-110", 2, 1, "#3a3a40")   # bands
    o += g.line("M-20,-110 L14,-110", 3, 1, "#8a8e98")                                                 # wishbone
    o += _r(-16, -186, -12, -40, "#b8bcc4", 3)                                                         # spear shaft (top)
    o += g.P([(-18, -186), (-14, -200), (-10, -186)], "#d8dce4", 3)                                    # spear tip
    o += g.P([(-12, -188), (-4, -178), (-12, -180)], "#b8bcc4", 2.5) + g.P([(-16, -188), (-24, -178), (-16, -180)], "#b8bcc4", 2.5)   # barbs
    o += _rim(-7, -140, -14)
    return o, g.GEAR_BBOX["HarpoonGun"]
