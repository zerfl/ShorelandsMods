"""Brings api.txt up to date with the game: update_api.py <game>/mods/_api.txt

api.txt is the function list the page shows: the _api.txt the host writes at start, with " @<version>" at the end of
each function line that a version after the first one added. A function not in api.txt yet gets the new file's version.
"""
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
LINE = re.compile(r"^(\w+)\(")
SINCE = re.compile(r" @(\d+\.\d+\.\d+)$")


def update(old, new):
    version = re.match(r"-- ShorelandsMods (\d+\.\d+\.\d+)", new).group(1)
    since = {}
    for line in old.split("\n"):
        if LINE.match(line):
            mark = SINCE.search(line)
            since[LINE.match(line).group(1)] = mark.group(1) if mark else None
    out = []
    for line in new.replace("\r", "").split("\n"):
        name = LINE.match(line)
        added = since.get(name.group(1), version) if name else None
        out.append(line + " @" + added if added else line)
    return "\n".join(out)


if __name__ == "__main__":
    path = os.path.join(HERE, "api.txt")
    with open(path, encoding="utf-8") as f:
        old = f.read()
    with open(sys.argv[1], encoding="utf-8-sig") as f:
        text = update(old, f.read())
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
