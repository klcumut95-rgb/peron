"""Kullanım: python -m citybuilder build|validate <şehir>"""
from __future__ import annotations

import sys

from .build import OUT_ROOT, build_city
from .validate import check


def main(argv: list[str]) -> int:
    if len(argv) != 2 or argv[0] not in ("build", "validate"):
        print(__doc__)
        return 2
    command, city = argv
    out = build_city(city) if command == "build" else OUT_ROOT / city
    errors = check(out)
    if errors:
        print("VALIDATE FAILED")
        for e in errors:
            print(" - " + e)
        return 1
    print("VALIDATE OK")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main(sys.argv[1:]))
