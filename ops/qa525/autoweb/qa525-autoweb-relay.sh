#!/data/data/com.termux/files/usr/bin/bash
# QA525 auto-web RELAY - runs on the Sponsor's phone (Termux).  glmdch has no egress (2026-12-05), so the phone carries
# the signed release to the host inbox.  The phone is NOT trusted: the host re-verifies the asset digest, the Sigstore
# attestation (offline, pinned gh + trusted root) and the envelope before applying anything.
#
#   one-time:  pkg install -y curl python openssh
#   usage:     bash qa525-autoweb-relay.sh soporte@sistema.granlogiamixta.cl 22107   (ONE ssh session, 1 password)
#              bash qa525-autoweb-relay.sh --local               (only prepares ~/storage/downloads/qa525-autoweb-<sha>)
# Output: one line QA525_RELAY=<UPLOADED|PREPARED|NOTHING|STOP> ...  No token, no secret: public GitHub API only.
set -euo pipefail
REPO="pablodominguez8375-2025/Modernizaci-n-GLMC-Milenio"
API="https://api.github.com/repos/$REPO"
INBOX="/srv/pmgm-qa525-autoweb-inbox"
TARGET="${1:-}"
PORT="${2:-22}"
[[ "$PORT" =~ ^[0-9]{1,5}$ ]] || { echo "QA525_RELAY=STOP PORT"; exit 2; }
[ -n "$TARGET" ] || { echo "QA525_RELAY=STOP ARGS (soporte@host | --local)"; exit 2; }
W="$(mktemp -d)"; trap 'rm -rf "$W"' EXIT
get() { curl -fsS --max-time 60 -H 'Accept: application/vnd.github+json' -H 'X-GitHub-Api-Version: 2022-11-28' "$1" -o "$2"; }
json() { python3 -I -c 'import json,sys; d=json.load(open(sys.argv[1])); print(eval(sys.argv[2], {"d": d}))' "$@"; }

get "$API/commits/dev" "$W/commits-dev.json" || { echo "QA525_RELAY=STOP GITHUB_UNREACHABLE"; exit 1; }
SHA="$(json "$W/commits-dev.json" 'd["sha"]')"
[[ "$SHA" =~ ^[0-9a-f]{40}$ ]] || { echo "QA525_RELAY=STOP HEAD_INVALID"; exit 1; }
if ! get "$API/releases/tags/qa-autoweb-$SHA" "$W/release.json" 2>/dev/null; then
  echo "QA525_RELAY=NOTHING dev=${SHA:0:12} (no auto-web release: manual change or still building)"; exit 0
fi
URL="$(json "$W/release.json" 'd["assets"][0]["browser_download_url"]')"
DIGEST="$(json "$W/release.json" 'd["assets"][0]["digest"]')"
[ "$(json "$W/release.json" 'len(d["assets"])')" = 1 ] || { echo "QA525_RELAY=STOP ASSET_CARDINALITY"; exit 1; }
curl -fsSL --max-time 1800 "$URL" -o "$W/asset.tar" || { echo "QA525_RELAY=STOP DOWNLOAD"; exit 1; }
GOT="sha256:$(sha256sum "$W/asset.tar" | cut -c1-64)"
[ "$GOT" = "$DIGEST" ] || { echo "QA525_RELAY=STOP DIGEST_MISMATCH"; exit 1; }
get "$API/attestations/$DIGEST" "$W/attestations.json" || { echo "QA525_RELAY=STOP ATTESTATION_UNAVAILABLE"; exit 1; }
mkdir "$W/$SHA" && mv "$W/commits-dev.json" "$W/release.json" "$W/asset.tar" "$W/attestations.json" "$W/$SHA/"

if [ "$TARGET" = "--local" ]; then
  OUT="$HOME/storage/downloads/qa525-autoweb-$SHA"; rm -rf "$OUT"; cp -r "$W/$SHA" "$OUT"
  echo "QA525_RELAY=PREPARED dev=${SHA:0:12} dir=$OUT  (subir la carpeta a $INBOX/$SHA y luego: printf '%s\n' $SHA > $INBOX/CURRENT.tmp && mv -f $INBOX/CURRENT.tmp $INBOX/CURRENT)"
  exit 0
fi
# ONE ssh session (one password): unpack the files first, switch CURRENT last (atomic rename), so the host never sees
# a half-copied candidate.  No sudo: the inbox belongs to soporte; root only reads and re-verifies it.
tar -C "$W" -cf - "$SHA" | ssh -p "$PORT" "$TARGET" \
  "set -e; rm -rf $INBOX/.incoming-$SHA; mkdir $INBOX/.incoming-$SHA; tar -C $INBOX/.incoming-$SHA -xf -; \
   rm -rf $INBOX/$SHA; mv $INBOX/.incoming-$SHA/$SHA $INBOX/$SHA; rmdir $INBOX/.incoming-$SHA; \
   printf '%s\n' $SHA > $INBOX/CURRENT.tmp; mv -f $INBOX/CURRENT.tmp $INBOX/CURRENT" \
  || { echo "QA525_RELAY=STOP UPLOAD"; exit 1; }
echo "QA525_RELAY=UPLOADED dev=${SHA:0:12} asset=${DIGEST:7:12}"
