#!/data/data/com.termux/files/usr/bin/bash
# QA525 auto-web RELAY - runs on the Sponsor's phone (Termux).  glmdch has no egress (2026-12-05), so the phone carries
# the signed release to the host inbox.  The phone is NOT trusted: the host re-verifies the asset digest, the Sigstore
# attestation (offline, pinned gh + trusted root) and the envelope before applying anything.
#
#   one-time:  pkg install -y curl python openssh
#              pinned host key (NO trust-on-first-use): put the glmdch known_hosts line, cotejada with the fingerprint the
#              Sponsor read ON the host (`ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub`), in
#              ~/.ssh/pmgm-glmdch-known_hosts.  Without that file the relay refuses to connect.
#   usage:     bash qa525-autoweb-relay.sh soporte@sistema.granlogiamixta.cl 22107   (ONE ssh session, 1 password)
#              bash qa525-autoweb-relay.sh --local               (only prepares ~/storage/downloads/qa525-autoweb-<sha>)
# Output: one line QA525_RELAY=<UPLOADED|PREPARED|NOTHING|STOP> ...  No token, no secret: public GitHub API only.
set -euo pipefail
REPO="pablodominguez8375-2025/Modernizacion-GLMC-Centenario"
API="https://api.github.com/repos/$REPO"
INBOX="${PMGM_RELAY_TEST_INBOX:-/srv/pmgm-qa525-autoweb-inbox}"  # override only for the hermetic test
TARGET="${1:-}"
PORT="${2:-22}"
[[ "$PORT" =~ ^[0-9]{1,5}$ ]] || { echo "QA525_RELAY=STOP PORT"; exit 2; }
[ -n "$TARGET" ] || { echo "QA525_RELAY=STOP ARGS (soporte@host | --local)"; exit 2; }
KNOWN="$HOME/.ssh/pmgm-glmdch-known_hosts"
W="$(mktemp -d)"; trap 'rm -rf "$W"' EXIT
RAND="$(od -An -N8 -tx1 /dev/urandom | tr -d ' \n')"
get() { curl -fsS --max-time 60 -H 'Accept: application/vnd.github+json' -H 'X-GitHub-Api-Version: 2022-11-28' "$1" -o "$2"; }
json() { python3 -I -c 'import json,sys; d=json.load(open(sys.argv[1])); print(eval(sys.argv[2], {"d": d}))' "$@"; }

# Contract v1.4: the NEWEST qa-autoweb-<sha> release (cumulative from its anchor), not only dev HEAD: a later push that
# only touched docs/tests/scripts publishes nothing (NO_WEB_CHANGE) and must not hide the pending web release.
get "$API/releases?per_page=30" "$W/releases.json" || { echo "QA525_RELAY=STOP GITHUB_UNREACHABLE"; exit 1; }
SHA="$(json "$W/releases.json" 'next((r["tag_name"][11:] for r in d if r.get("tag_name", "").startswith("qa-autoweb-")), "")')"
if [ -z "$SHA" ]; then
  echo "QA525_RELAY=NOTHING (no auto-web release published: nothing new for the web)"; exit 0
fi
[[ "$SHA" =~ ^[0-9a-f]{40}$ ]] || { echo "QA525_RELAY=STOP RELEASE_TAG_INVALID"; exit 1; }
# The host's fetch reads the candidate commit through the commits/dev slot of the inbox (the phone is not trusted:
# the host re-verifies the attested envelope, which names the candidate sha and the dev workflow ref).
get "$API/commits/$SHA" "$W/commits-dev.json" || { echo "QA525_RELAY=STOP GITHUB_UNREACHABLE"; exit 1; }
[ "$(json "$W/commits-dev.json" 'd["sha"]')" = "$SHA" ] || { echo "QA525_RELAY=STOP COMMIT_MISMATCH"; exit 1; }
get "$API/releases/tags/qa-autoweb-$SHA" "$W/release.json" || { echo "QA525_RELAY=STOP GITHUB_UNREACHABLE"; exit 1; }
URL="$(json "$W/release.json" 'd["assets"][0]["browser_download_url"]')"
DIGEST="$(json "$W/release.json" 'd["assets"][0]["digest"]')"
[ "$(json "$W/release.json" 'len(d["assets"])')" = 1 ] || { echo "QA525_RELAY=STOP ASSET_CARDINALITY"; exit 1; }
curl -fsSL --max-time 1800 "$URL" -o "$W/asset.tar" || { echo "QA525_RELAY=STOP DOWNLOAD"; exit 1; }
GOT="sha256:$(sha256sum "$W/asset.tar" | cut -c1-64)"
[ "$GOT" = "$DIGEST" ] || { echo "QA525_RELAY=STOP DIGEST_MISMATCH"; exit 1; }
get "$API/attestations/$DIGEST" "$W/attestations.json" || { echo "QA525_RELAY=STOP ATTESTATION_UNAVAILABLE"; exit 1; }
mkdir "$W/$SHA" && mv "$W/commits-dev.json" "$W/release.json" "$W/asset.tar" "$W/attestations.json" "$W/$SHA/"

if [ "$TARGET" = "--local" ]; then
  OUT="$HOME/storage/downloads/qa525-autoweb-$SHA"
  [ ! -e "$OUT" ] || { echo "QA525_RELAY=STOP LOCAL_EXISTS $OUT (no-clobber: revisar o mover a mano)"; exit 1; }
  cp -r "$W/$SHA" "$OUT"
  echo "QA525_RELAY=PREPARED dev=${SHA:0:12} dir=$OUT  (subir la carpeta a $INBOX/$SHA y luego: printf '%s\n' $SHA > $INBOX/CURRENT.tmp && mv -f $INBOX/CURRENT.tmp $INBOX/CURRENT)"
  exit 0
fi
[ -s "$KNOWN" ] || { echo "QA525_RELAY=STOP HOSTKEY_NOT_PINNED ($KNOWN)"; exit 1; }
# ONE ssh session (one password), host key PINNED (no TOFU).  Remote side, no sudo (inbox owned by soporte):
#  * never deletes: an existing <sha> dir is kept if its asset has the release digest, otherwise STOP;
#  * a new one is unpacked under a unique temp name and moved into place with `mv -T` (fails if it appeared meanwhile);
#  * CURRENT is switched LAST through a unique temp file + atomic rename, only to a complete, digest-checked payload.
H="${DIGEST#sha256:}"
tar -C "$W" -cf - "$SHA" | ssh -p "$PORT" -o StrictHostKeyChecking=yes -o UserKnownHostsFile="$KNOWN" \
    -o GlobalKnownHostsFile=/dev/null "$TARGET" \
  "set -eu; S=$INBOX/$SHA; T=$INBOX/.incoming-$SHA-$RAND; \
   if [ -e \"\$S\" ]; then cat >/dev/null; \
   else mkdir \"\$T\"; tar -C \"\$T\" -xf -; mv -T \"\$T/$SHA\" \"\$S\"; rmdir \"\$T\"; fi; \
   echo '$H  '\"\$S/asset.tar\" | sha256sum -c --status || { echo EXISTING_PAYLOAD_MISMATCH; exit 3; }; \
   printf '%s\\n' $SHA > $INBOX/.CURRENT-$RAND; mv -f $INBOX/.CURRENT-$RAND $INBOX/CURRENT" \
  || { echo "QA525_RELAY=STOP UPLOAD"; exit 1; }
echo "QA525_RELAY=UPLOADED dev=${SHA:0:12} asset=${DIGEST:7:12}"
