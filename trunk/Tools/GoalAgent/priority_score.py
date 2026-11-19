"""Goal Agent gap scorer (Agents/27-GoalAgent.md).

Reads the gap register (gaps.json), scores every gap with priority_score() and prints them
highest priority first. Only gaps with status "confirmed-missing" are ranked: an unverified
feature is not a missing feature. Blocked gaps (unmet dependencies) are ranked but cannot be
picked until their dependencies are met.

Usage:  python trunk/Tools/GoalAgent/priority_score.py [path/to/gaps.json]
"""
import json
import os
import sys


def priority_score(impact, urgency, confidence, risk):
    """
    All inputs scored from 0 to 10.
    Higher scores = higher priority.
    """
    score = (
        0.35 * impact +
        0.25 * urgency +
        0.25 * confidence -
        0.15 * risk
    )
    return round(max(0, score), 2)


def blocked(gap, by_id):
    """A gap is blocked while any dependency is an open gap or an external prerequisite."""
    for dep in gap.get("depends_on", []):
        other = by_id.get(dep)
        if other is None or other["status"] != "done":
            return True
    return False


def rank(gaps):
    by_id = {g["id"]: g for g in gaps}
    ranked = []
    for g in gaps:
        if g["status"] not in ("confirmed-missing", "done"):
            continue
        s = g["scores"]
        for k in ("impact", "urgency", "confidence", "risk"):
            if not 0 <= s[k] <= 10:
                raise ValueError("%s: %s must be 0-10" % (g["id"], k))
        g["priority"] = priority_score(s["impact"], s["urgency"], s["confidence"], s["risk"])
        g["blocked"] = blocked(g, by_id)
        ranked.append(g)
    ranked.sort(key=lambda g: -g["priority"])
    return ranked


def main():
    path = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "gaps.json")
    with open(path, encoding="utf-8") as f:
        gaps = json.load(f)["gaps"]
    ranked = rank(gaps)
    open_gaps = [g for g in ranked if g["status"] == "confirmed-missing"]
    if not open_gaps:
        print("No confirmed gaps. Every GDD requirement checked is implemented; nothing to build.")
        return
    print("%-4s %-8s %-48s %4s %4s %4s %4s  %s" % ("ID", "Priority", "Gap", "Imp", "Urg", "Conf", "Risk", "State"))
    for g in ranked:
        s = g["scores"]
        state = "done" if g["status"] == "done" else ("BLOCKED" if g["blocked"] else "ready")
        print("%-4s %-8.2f %-48s %4d %4d %4d %4d  %s" % (g["id"], g["priority"], g["title"][:48], s["impact"], s["urgency"], s["confidence"], s["risk"], state))
    pick = next((g for g in open_gaps if not g["blocked"]), None)
    if pick:
        print("\nNext to build (awaiting Studio Director approval): %s %s (%.2f)" % (pick["id"], pick["title"], pick["priority"]))
    else:
        print("\nEvery open gap is blocked by a dependency.")
    unverified = [g for g in gaps if g["status"] == "unverified"]
    if unverified:
        print("Unverified (not scored, not treated as missing): " + ", ".join(g["id"] for g in unverified))


if __name__ == "__main__":
    main()
