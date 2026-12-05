#!/usr/bin/env bash
# Run in the Codespace terminal after activating a Personal licence in Unity Hub.
# Saves UNITY_LICENSE, UNITY_EMAIL and UNITY_PASSWORD as repository secrets. Nothing is printed or committed.
set -euo pipefail
ULF="$HOME/.local/share/unity3d/Unity/Unity_lic.ulf"
[ -f "$ULF" ] || { echo "No licence file at $ULF. In Unity Hub: Preferences > Licenses > Add > Get a free personal license."; exit 1; }
unset GITHUB_TOKEN   # the Codespace token can't write secrets; log in as yourself instead
gh auth status >/dev/null 2>&1 || gh auth login --hostname github.com --git-protocol https --web --scopes repo
REPO=$(git -C "$(dirname "$0")/../.." remote get-url origin | sed -E 's#.*github.com[:/]([^/]+/[^/.]+)(\.git)?$#\1#')
gh secret set UNITY_LICENSE --repo "$REPO" < "$ULF"
read -rp "Unity account email: " EMAIL; printf '%s' "$EMAIL" | gh secret set UNITY_EMAIL --repo "$REPO"
read -rsp "Unity account password: " PW; echo; printf '%s' "$PW" | gh secret set UNITY_PASSWORD --repo "$REPO"
echo "Saved 3 secrets to $REPO. Go to the Actions tab > Build Quest APK > Run workflow."
