"""Calculates the refrigerant tables of UILibrary.Wpf with CoolProp (MIT license, https://github.com/CoolProp/CoolProp).

    pip install CoolProp==8.1.0
    python tools/Refrigerants/make.py

Writes src/UILibrary.Wpf/Instruments/Refrigerants.bin and, for the tests, tests/UILibrary.Wpf.Tests/Refrigerants.csv.
Enthalpy and entropy are 200 kJ/kg and 1 kJ/(kg K) for saturated liquid at 0 °C.
"""
import gzip, math, multiprocessing, os, random, struct
import numpy as np
import CoolProp
from CoolProp import AbstractState

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
FLUIDS = {"R744": "R744", "R717": "R717", "R290": "R290", "R600a": "R600a", "R134a": "R134a", "R1234yf": "R1234yf", "R1234ze": "R1234ze(E)", "R32": "R32",
          "R404A": "R404A", "R407C": "R407C", "R410A": "R410A", "R507A": "R507A",
          "R448A": "R448A.mix", "R449A": "R449A.mix", "R452A": "R452A.mix", "R454C": "R454C.mix", "R455A": "R455A.mix", "R513A": "R513A.mix"}
LEVELS, NODES = 70, 21
X = [(i / (NODES - 1)) ** 1.5 for i in range(NODES)]  # closer together near the dome, where the lines bend


class Fluid:
    def __init__(self, name):
        self.s = AbstractState("HEOS", name)
        self.is_mix = name.endswith(".mix")
        self.middle = self.s.rhomolar_critical()  # kept, because it is slow for a blend
        self.tc, self.pc = self.s.T_critical(), self.s.p_critical()
        self.tmin = max(self.s.Ttriple() + 0.5, 273.15 - 60)
        self.coldest = max(self.s.Ttriple() + 4, 273.15 - 60)  # of the liquid: under pressure carbon dioxide freezes a little sooner
        self.tmax = min(self.s.Tmax(), 273.15 + 200)
        self.h0 = self.s0 = 0
        h, s = self.sat_t(273.15, 0)[1:]
        self.h0, self.s0 = h - 200, s - 1
        if self.is_mix: self.curves = [self.curve(q) for q in (0, 1)]

    def values(self):
        return self.s.hmass() / 1000 - self.h0, self.s.smass() / 1000 - self.s0

    def sat_t(self, t, q):
        self.s.unspecify_phase()
        self.s.update(CoolProp.QT_INPUTS, q, t)
        return (self.s.p(), *self.values())

    def curve(self, q):
        """Saturation of a blend at every half degree. CoolProp misses some points here and there; they are left out."""
        found = []
        for t in np.arange(self.tmin - 16, self.tc, 0.5):
            try: found.append((t, *self.sat_t(t, q), self.s.rhomolar()))
            except ValueError: pass
        # Near the top, asking by pressure finds more.
        for part in np.arange(0.5, 0.95, 0.005):
            self.s.unspecify_phase()
            try: self.s.update(CoolProp.PQ_INPUTS, part * self.pc, q)
            except ValueError: continue
            found.append((self.s.T(), part * self.pc, *self.values(), self.s.rhomolar()))
        rows = np.array(sorted(r for r in found if r[1] < 0.95 * self.pc))
        # A few answers are wrong. All right ones lie on one smooth curve.
        while True:
            fit = np.polynomial.Polynomial.fit(1 / rows[:, 0], np.log(rows[:, 1]), 4)
            off = np.abs(fit(1 / rows[:, 0]) - np.log(rows[:, 1]))
            if off.max() < 0.01: break
            rows = np.delete(rows, off.argmax(), 0)
        rows = [r for i, r in enumerate(rows) if i == 0 or r[0] - rows[i - 1][0] > 1e-3 and r[1] > rows[i - 1][1]]
        gap = max(b[0] - a[0] for a, b in zip(rows, rows[1:]))
        print(f"  q={q}: {len(rows)} points up to {rows[-1][1] / self.pc:.3f} of the critical pressure, widest gap {gap} K")
        assert gap <= 6 and len(rows) > 200  # a straight line over that is wrong by 0.1 % of the pressure
        return np.array(rows)

    def sat_p(self, p, q):
        if self.is_mix:
            c = self.curves[q]
            if p > c[-1][1]: raise ValueError("above the last point")
            t = np.interp(math.log(max(p, c[0][1])), np.log(c[:, 1]), c[:, 0])
            return (float(t), float(np.interp(t, c[:, 0], c[:, 2])), float(np.interp(t, c[:, 0], c[:, 3])))
        self.s.unspecify_phase()
        self.s.update(CoolProp.PQ_INPUTS, p, q)
        return (self.s.T(), *self.values())

    def at(self, p, t, phase=None):
        # CoolProp finds the phase of a single fluid itself. For a blend it has to be told.
        if phase is None or not self.is_mix: self.s.unspecify_phase()
        elif phase == CoolProp.iphase_supercritical: return self.dense(p, t)
        else: self.s.specify_phase(phase)
        self.s.update(CoolProp.PT_INPUTS, p, t)
        return self.values()

    def dense(self, p, t):
        """A blend above the critical pressure, where the search of CoolProp can hang. There is one density for each pressure."""
        self.s.specify_phase(CoolProp.iphase_gas)
        # From the boiling liquid, as in between liquid and vapor the equations swing wildly.
        boiling = self.curves[0]
        lo = hi = np.interp(t, boiling[:, 0], boiling[:, 4]) * 0.999 if t < boiling[-1][0] else self.middle if t < self.tc else 0.02 * self.middle
        while True:
            # Upwards to the first density with enough pressure. Much higher ones are outside the equations.
            self.s.update(CoolProp.DmolarT_INPUTS, hi, t)
            if self.s.p() >= p: break
            lo, hi = hi, hi * 1.03
        for _ in range(30):
            density = (lo + hi) / 2
            self.s.update(CoolProp.DmolarT_INPUTS, density, t)
            if self.s.p() < p: lo = density
            else: hi = density
        assert abs(self.s.p() / p - 1) < 1e-4, (p, t)
        return self.values()


def side(fluid, p, near, far, phase):
    """Temperature and entropy at the nodes from the dome, near, to the end of the table, far. Each is (temperature, enthalpy, entropy)."""
    if abs(far[1] - near[1]) < 1e-6: return [near[0]] * NODES, [near[2]] * NODES, near[1]
    # A close row of temperatures, then between them for even steps of enthalpy.
    row = [near]
    for i in range(1, 201):
        t = near[0] + (far[0] - near[0]) * (i / 200) ** 2
        try: row.append((t, *fluid.at(p, t, phase)))
        except ValueError:
            # Right at the dome CoolProp may not find the phase, and the next point does. For blends near the critical point that is a wider strip.
            if abs(t - near[0]) > (12 if fluid.is_mix and 0.8 < p / fluid.pc < 1.5 else 1.5 if fluid.is_mix else 0.5): raise
    row = [r for i, r in enumerate(row) if i == 0 or (r[1] - row[i - 1][1]) * (far[1] - near[1]) > 0]
    if row[-1][1] < row[0][1]: row = row[::-1]
    h = [r[1] for r in row]
    want = [near[1] + (far[1] - near[1]) * x for x in X]
    return list(np.interp(want, h, [r[0] for r in row])), list(np.interp(want, h, [r[2] for r in row])), far[1]


def table(fluid):
    # A blend is still partly vapor below the dew line, so the table starts there.
    low, top = fluid.sat_t(fluid.tmin, 1)[0], max(1.5 * fluid.pc, 0)
    if fluid.pc > 7e6 and fluid.tc < 320: top = 2.2 * fluid.pc  # carbon dioxide works above its critical point
    low = max(low, 0.1e5)
    # Close to the critical point the dome bends most.
    near = [0.9, 0.94, 0.965, 0.98, 0.99, 0.996, 0.999, 1.0, 1.004, 1.015, 1.04, 1.08]
    down = np.geomspace(low, fluid.pc * 0.86, LEVELS - len(near) - 12)
    up = np.geomspace(fluid.pc * 1.13, top, 12)
    levels = [*down, *(fluid.pc * n for n in near), *up]
    fluid.s.unspecify_phase()
    # Blends cannot be calculated right up to the critical point. The dome is closed from the last sure points.
    for part in (0.985, 0.97, 0.95, 0.94, 0.93, 0.92, 0.91, 0.9, 0.89, 0.88, 0.87, 0.86, 0.85, 0.84, 0.82, 0.8):
        try:
            a, b = fluid.sat_p(part * fluid.pc, 0), fluid.sat_p(part * fluid.pc, 1)
            c, d = fluid.sat_p((part - 0.05) * fluid.pc, 0), fluid.sat_p((part - 0.05) * fluid.pc, 1)
            if a[1] < b[1] and c[1] < a[1]: break
        except ValueError: pass
    else: raise ValueError("no dome")
    fluid.part, sure = part, part * fluid.pc
    # The middle of the dome goes on in a straight line.
    hc, sc = ((a[i] + b[i]) / 2 + ((a[i] + b[i]) - (c[i] + d[i])) / 2 * (1 - part) / 0.05 for i in (1, 2))
    rows = []
    for p in levels:
        if p < fluid.pc * 0.9999:
            if p <= sure: liquid, vapor = fluid.sat_p(p, 0), fluid.sat_p(p, 1)
            else:
                part, rest = math.sqrt((fluid.pc - p) / (fluid.pc - sure)), (fluid.pc - p) / (fluid.pc - sure)
                liquid = (fluid.tc + (a[0] - fluid.tc) * rest, hc + (a[1] - hc) * part, sc + (a[2] - sc) * part)
                vapor = (fluid.tc + (b[0] - fluid.tc) * rest, hc + (b[1] - hc) * part, sc + (b[2] - sc) * part)
            phases = (CoolProp.iphase_liquid, CoolProp.iphase_gas)
        else:
            if p < fluid.pc * 1.0001 or fluid.is_mix and p < fluid.pc * 1.1: middle = fluid.tc + 25 * (p / fluid.pc - 1)
            else:
                lo, hi = fluid.tc - 5, fluid.tc + 60
                for _ in range(50):
                    middle = (lo + hi) / 2
                    if fluid.at(p, middle, CoolProp.iphase_supercritical)[0] < hc: lo = middle
                    else: hi = middle
            liquid = vapor = (middle, hc, sc if p < fluid.pc * 1.0001 or fluid.is_mix and p < fluid.pc * 1.1 else fluid.at(p, middle, CoolProp.iphase_supercritical)[1])
            phases = (CoolProp.iphase_supercritical, CoolProp.iphase_supercritical)
        if fluid.is_mix and 0.94 < p / fluid.pc < 1.1:
            # CoolProp cannot do blends this close to the critical point. Filled in below.
            rows.append((p, liquid, vapor))
            continue
        cold = (fluid.coldest, *fluid.at(p, fluid.coldest, phases[0])) if liquid[0] - fluid.coldest > 0.01 else liquid
        hot = (fluid.tmax, *fluid.at(p, fluid.tmax, CoolProp.iphase_gas if p < fluid.pc else CoolProp.iphase_supercritical))
        assert cold[1] <= liquid[1] <= vapor[1] <= hot[1], p
        tl, sl, hmin = side(fluid, p, liquid, cold, phases[0])
        tv, sv, hmax = side(fluid, p, vapor, hot, phases[1])
        assert all(a >= b for v in (tl, sl) for a, b in zip(v, v[1:])) and all(a <= b for v in (tv, sv) for a, b in zip(v, v[1:])), p
        rows.append([p / 1e5, hmin, liquid[1], vapor[1], hmax, *(t - 273.15 for t in tl), *sl, *(t - 273.15 for t in tv), *sv])
    for i, row in enumerate(rows):
        if len(row) > 3: continue
        before, after = rows[i - 1], next(r for r in rows[i:] if len(r) > 3)
        p, liquid, vapor = row
        part = math.log(p / 1e5 / before[0]) / math.log(after[0] / before[0])
        new = [a + (b - a) * part for a, b in zip(before, after)]
        (new[0], new[2], new[3]) = (p / 1e5, liquid[1], vapor[1])
        # At the dome the numbers are known, and further away they come from both sides.
        for start, value in ((5, liquid[0] - 273.15), (5 + NODES, liquid[2]), (5 + 2 * NODES, vapor[0] - 273.15), (5 + 3 * NODES, vapor[2])):
            off = value - new[start]
            for j in range(NODES): new[start + j] += off * (1 - X[j])
        rows[i] = new
    return rows


def one(item):
    """The table and the checks of one refrigerant."""
    name, coolprop = item
    random.seed(name)
    fluid = Fluid(coolprop)
    rows, checks = table(fluid), []
    assert len(rows) == LEVELS and all(math.isfinite(v) for r in rows for v in r), name
    code = name.encode()
    data = struct.pack("<B", len(code)) + code + struct.pack("<ff", fluid.pc / 1e5, fluid.tc - 273.15) + b"".join(struct.pack(f"<{len(r)}f", *r) for r in rows)
    for q, kind in ((0, "bubble"), (1, "dew")):
        for i in range(12):
            t = fluid.tmin + 1 + (min(fluid.tc - (12 if fluid.is_mix else 3), 273.15 + 90) - fluid.tmin - 1) * i / 11
            try: p, h, s = fluid.sat_t(t, q)
            except ValueError: continue
            if p > 0.11e5: checks.append(f"{name},{p/1e5:.6g},{t-273.15:.6g},{h:.6g},{s:.6g},{kind}")
    n = 0
    while n < 60:
        p = math.exp(random.uniform(math.log(rows[0][0] * 1e5), math.log(rows[-1][0] * 1e5)))
        t = random.uniform(fluid.coldest + 1, fluid.tmax - 1)
        # Not where the dome is closed by estimate, nor where a blend is bridged.
        if fluid.pc * fluid.part < p < fluid.pc * (1.13 if fluid.is_mix else 1): continue
        phase = CoolProp.iphase_supercritical
        if p < fluid.pc:
            bubble, dew = fluid.sat_p(p, 0)[0], fluid.sat_p(p, 1)[0]
            if bubble - 1 < t < dew + 1: continue
            phase = CoolProp.iphase_gas if t > dew else CoolProp.iphase_liquid
        try: h, s = fluid.at(p, t, phase)
        except ValueError: continue
        checks.append(f"{name},{p/1e5:.6g},{t-273.15:.6g},{h:.6g},{s:.6g},single")
        n += 1
    print(name, "dome up to", fluid.part, flush=True)
    return data, checks


def main():
    with multiprocessing.Pool(min(8, os.cpu_count())) as pool: results = pool.map(one, FLUIDS.items(), 1)
    data = struct.pack("<iii", len(FLUIDS), LEVELS, NODES) + b"".join(d for d, _ in results)
    with open(os.path.join(ROOT, "src", "UILibrary.Wpf", "Instruments", "Refrigerants.bin"), "wb") as f: f.write(gzip.compress(data, 9, mtime=0))
    with open(os.path.join(ROOT, "tests", "UILibrary.Wpf.Tests", "Refrigerants.csv"), "w", newline="\r\n") as f:
        f.write("\n".join(["name,pressure,temperature,enthalpy,entropy,kind", *(c for _, checks in results for c in checks)]) + "\n")


if __name__ == "__main__": main()
