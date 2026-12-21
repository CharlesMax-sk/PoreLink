"""Generate the distribution notice in a copy of VERTIM. No HOLE input is edited."""

DISPLAY = [
    " libquadmath (LGPL 2.1) Copyright (C) 1991-2019 Free Software Foundation, Inc.",
    " Copyright (C) 1993 by Sun Microsystems, Inc. All rights reserved.",
    " See licenses/runtime/libquadmath-LGPL-2.1.txt in the PoreLink application folder."
]


def instrument(raw):
    """Use the three blank display lines, preserving the number of output lines."""
    lines = raw.decode("ascii").splitlines()
    if len(lines) != 15 or [i for i,l in enumerate(lines) if l == "     &' ',"] != [5,8,10]:
        raise ValueError("Unexpected VERTIM layout")
    if not all(s in raw for s in [b"2.2.005", b"Apache License", b"holeprogram.org"]):
        raise ValueError("Missing HOLE metadata")
    messages = []
    for text in DISPLAY:
        messages += ["     &'" + text[:48] + "'//", "     &'" + text[48:] + "',"]
    header = ["C PoreLink 0.5.1, 2026-12-21. Modified generated display only.",
              "C Added runtime credits in place of three blank output lines."]
    return ("\r\n".join(header + lines[:5] + messages + [lines[6], lines[7], lines[9]]
                       + lines[11:]) + "\r\n").encode("ascii")
