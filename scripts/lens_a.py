"""card-value の2回分（乱数の種違い）から「価値 − 目標」を出す。
目標（rules.md の決め方）: 1〜2コストは0、3〜7コストは同じコストの一番強い通常ユニット、8コスト以上は4〜7コストで一番強い通常ユニット
python lens_a.py a.json b.json"""
import json
import re
import sys

sys.stdout.reconfigure(encoding="utf-8")

a, b = (json.load(open(p, encoding="utf-8")) for p in sys.argv[1:3])
cost = {}
for name in a["value"]:
    m = re.match(r"通常(\d+) ", name) or re.search(r"(\d+)(?: \d+/\d+)?$", name)
    cost[name] = int(m.group(1))
names = list(a["value"])
val = {n: (a["value"][n] + b["value"][n]) / 2 for n in names}
ci = {n: ((a["ci95"][n] ** 2 + b["ci95"][n] ** 2) ** 0.5) / 2 for n in names}
van = {}
for n in names:
    if n.startswith("通常"):
        van.setdefault(cost[n], []).append(val[n])
best = {c: max(v) for c, v in van.items()}
hi = max(best[c] for c in range(4, 8) if c in best)


def target(c):
    if c <= 2:
        return 0.0
    if c >= 8:
        return hi
    return best.get(c, hi)


rows = []
for n in names:
    if n.startswith("通常"):
        continue
    t = target(cost[n])
    da, db = a["value"][n] - t, b["value"][n] - t
    rows.append((val[n] - t, n, cost[n], val[n], ci[n], t, da, db))
rows.sort(reverse=True)
print("目標:", {c: round(target(c), 1) for c in sorted(set(cost.values()))})
print("通常ユニット:", {n: round(val[n], 1) for n in names if n.startswith("通常")})
print("| カード | コスト | 価値 | ±(2回平均) | 目標 | 差 | 種1の差 | 種2の差 | 判定 |")
print("|---|---|---|---|---|---|---|---|---|")
for d, n, c, v, e, t, da, db in rows:
    flag = "**強すぎ**" if da > 2 and db > 2 else "**弱すぎ**" if da < -2 and db < -2 else ("境目" if abs(d) > 1.5 else "")
    print(f"| {n} | {c} | {v:+.1f} | {e:.1f} | {t:+.1f} | {d:+.1f} | {da:+.1f} | {db:+.1f} | {flag} |")
