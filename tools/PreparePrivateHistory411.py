#!/usr/bin/env python3
"""Private candidate only: preserve trees, topology, messages and dates; never force-push."""
import json, os, re, subprocess, sys, urllib.request
from pathlib import Path

IDENTITY = re.compile(rb"^(author|committer) (.*) <([^<>\r\n]+)> (\d+ [+-]\d{4})$")
LOGIN = re.compile(r"^[A-Za-z0-9-]+(?:\[bot\])?$")

def git(*args, data=None):
    result = subprocess.run(["git", *args], input=data, stdout=subprocess.PIPE,
                            stderr=subprocess.PIPE, check=True)
    return result.stdout

def github_identity(repo, oid, role):
    url = f"https://api.github.com/repos/{repo}/commits/{oid}"
    request = urllib.request.Request(url, headers={
        "Authorization": "Bearer " + os.environ["GH_TOKEN"],
        "Accept": "application/vnd.github+json",
        "X-GitHub-Api-Version": "2022-11-28"})
    with urllib.request.urlopen(request, timeout=30) as response:
        data = json.load(response)
    if data.get("sha") != oid:
        raise ValueError("Commit identity mismatch")
    return data

def parse(raw):
    header, sep, body = raw.partition(b"\n\n")
    if not sep:
        raise ValueError("Malformed commit")
    fields = []
    for line in header.split(b"\n"):
        if line.startswith(b" "):
            if not fields:
                raise ValueError("Malformed continuation")
            fields[-1] += b"\n" + line
        else:
            fields.append(line)
    return fields, body

def candidate():
    repo = os.environ["GITHUB_REPOSITORY"]
    owner = repo.split("/")[0]
    source = os.environ["GITHUB_SHA"]
    if not re.fullmatch(r"[a-f0-9]{40}", source):
        raise ValueError("Invalid source")
    if git("rev-parse", "--is-shallow-repository").strip() != b"false":
        raise ValueError("Shallow checkout")
    ids = git("rev-list", "--topo-order", "--reverse", source).decode("ascii").splitlines()
    if not ids or ids[-1] != source:
        raise ValueError("Invalid history order")
    report = {"schema": 1, "source": source, "commits": len(ids),
              "unresolved": 0, "rewritten": 0, "signatures_removed": 0,
              "status": "REVIEW_REQUIRED"}
    mapping = {}
    plan = []
    # Preflight every identity before creating even one candidate commit.
    for oid in ids:
        raw = git("cat-file", "commit", oid)
        fields, body = parse(raw)
        metadata = github_identity(repo, oid, None)
        identities = {}
        for field in fields:
            if field.startswith((b"author ", b"committer ")):
                match = IDENTITY.fullmatch(field)
                if not match:
                    raise ValueError("Unsupported identity format")
                role = match[1].decode("ascii")
                if role in identities:
                    raise ValueError("Duplicate identity")
                account = metadata.get(role)
                # Use only GitHub-resolved account attribution. Never guess who
                # owns an unlinked address or reattribute it to the maintainer.
                if not isinstance(account, dict) or not isinstance(account.get("id"), int) or account["id"] <= 0 or not isinstance(account.get("login"), str) or not LOGIN.fullmatch(account["login"]):
                    report["unresolved"] += 1
                    identities[role] = None
                    continue
                login = account["login"]
                name = "karlexsei-sketch aka Pzynex" if login.lower() == owner.lower() else login
                email = str(account["id"]) + "+" + login + "@users.noreply.github.com"
                identities[role] = match[1] + b" " + name.encode("utf-8") + b" <" + email.encode("ascii") + b"> " + match[4]
            elif field.startswith((b"tree ", b"parent ", b"encoding ", b"gpgsig ", b"gpgsig-sha256 ")):
                pass
            else:
                raise ValueError("Unsupported commit header")
        if set(identities) != {"author", "committer"}:
            raise ValueError("Missing identity")
        plan.append((oid, fields, body, identities))
    if report["unresolved"]:
        report["status"] = "UNLINKED_IDENTITIES_BLOCKED"
        return report
    for oid, fields, body, identities in plan:
        rewritten = []
        for field in fields:
            if field.startswith(b"parent "):
                parent = field[7:].decode("ascii")
                rewritten.append(b"parent " + mapping[parent].encode("ascii"))
            elif field.startswith((b"author ", b"committer ")):
                rewritten.append(identities[field.split(b" ", 1)[0].decode("ascii")])
            elif field.startswith((b"gpgsig ", b"gpgsig-sha256 ")):
                report["signatures_removed"] += 1
            else:
                rewritten.append(field)
        raw = b"\n".join(rewritten) + b"\n\n" + body
        new = git("hash-object", "-t", "commit", "-w", "--stdin", data=raw).decode("ascii").strip()
        check = git("cat-file", "commit", new)
        if check != raw:
            raise ValueError("Candidate object mismatch")
        new_fields, new_body = parse(check)
        if new_body != body or [f for f in fields if f.startswith(b"tree ")] != [f for f in new_fields if f.startswith(b"tree ")]:
            raise ValueError("Source or message mismatch")
        mapping[oid] = new
        report["rewritten"] += 1
    new_head = mapping[source]
    if git("rev-parse", source + "^{tree}") != git("rev-parse", new_head + "^{tree}"):
        raise ValueError("Head tree mismatch")
    reachable = set(git("rev-list", new_head).decode("ascii").splitlines())
    if reachable != set(mapping.values()) or len(reachable) != len(ids):
        raise ValueError("Commit count or topology mismatch")
    branch = "privacy-review-" + os.environ["GITHUB_RUN_ID"] + "-" + os.environ["GITHUB_RUN_ATTEMPT"]
    if not re.fullmatch(r"privacy-review-[0-9]+-[0-9]+", branch):
        raise ValueError("Invalid candidate ref")
    # No existing branch can be overwritten; original main and all old refs remain.
    if git("ls-remote", "--heads", "origin", "refs/heads/" + branch).strip():
        raise ValueError("Candidate branch exists")
    git("push", "origin", new_head + ":refs/heads/" + branch)
    report.update(status="CANDIDATE_STAGED_PRIVATE", candidate=new_head, branch=branch)
    return report

if __name__ == "__main__":
    output = Path(sys.argv[1])
    try:
        result = candidate()
    except Exception:
        # Exceptions can contain remote request metadata. Do not print them.
        result = {"schema": 1, "status": "CANDIDATE_INCOMPLETE"}
    output.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(result))
    if result["status"] != "CANDIDATE_STAGED_PRIVATE":
        sys.exit(1)
