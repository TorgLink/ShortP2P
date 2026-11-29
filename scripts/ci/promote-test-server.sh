#!/usr/bin/env bash
# Checkout ShortP2P branch into /shortp2p_server on a remote host and start
# ShortP2P.MessengerServer.Api with nohup (survives SSH disconnect, no TTY spam).
#
# Required env (Actions secrets / session — never commit real secrets):
#   SSH_HOST, SSH_USER
#   SSH_KEY or SSH_PASSWORD
#   BRANCH — git branch/tag/ref to check out
# Optional:
#   SSH_PORT              — default 22
#   REMOTE_ROOT           — default /shortp2p_server
#   REPO_URL              — default https://github.com/TorgLink/ShortP2P.git
#   API_PROJECT_REL       — default src/Server/ShortP2P.MessengerServer.Api
#   DOTNET_CONFIGURATION  — default Release
#   GIT_TOKEN             — optional PAT for private clone (x-access-token)
#   API_BASE_URL, TARGET_LABEL — log hints
#   ASPNETCORE_URLS       — optional override (default from appsettings / https://0.0.0.0:51111)
set -euo pipefail

: "${SSH_HOST:?SSH_HOST is required}"
: "${SSH_USER:?SSH_USER is required}"
: "${BRANCH:?BRANCH is required}"

SSH_PORT="${SSH_PORT:-22}"
REMOTE_ROOT="${REMOTE_ROOT:-/shortp2p_server}"
REPO_URL="${REPO_URL:-https://github.com/TorgLink/ShortP2P.git}"
API_PROJECT_REL="${API_PROJECT_REL:-src/Server/ShortP2P.MessengerServer.Api}"
DOTNET_CONFIGURATION="${DOTNET_CONFIGURATION:-Release}"
TARGET_LABEL="${TARGET_LABEL:-test-server}"
API_BASE_URL="${API_BASE_URL:-}"
GIT_TOKEN="${GIT_TOKEN:-}"
SSH_KEY="${SSH_KEY:-}"
SSH_PASSWORD="${SSH_PASSWORD:-}"

if [[ -z "${SSH_KEY}" && -z "${SSH_PASSWORD}" ]]; then
  echo "Provide SSH_KEY or SSH_PASSWORD (session/secret only)." >&2
  exit 1
fi

umask 077
key_file=""
cleanup() {
  if [[ -n "${key_file}" ]]; then
    rm -f "${key_file}"
  fi
}
trap cleanup EXIT

ssh_opts=(
  -p "${SSH_PORT}"
  -o StrictHostKeyChecking=accept-new
)
ssh_prefix=()

if [[ -n "${SSH_KEY}" ]]; then
  key_file="$(mktemp)"
  printf '%s\n' "${SSH_KEY}" > "${key_file}"
  chmod 600 "${key_file}"
  ssh_opts+=(-i "${key_file}" -o IdentitiesOnly=yes -o BatchMode=yes)
elif [[ -n "${SSH_PASSWORD}" ]]; then
  if ! command -v sshpass >/dev/null 2>&1; then
    echo "sshpass is required for password auth." >&2
    exit 1
  fi
  ssh_opts+=(
    -o PreferredAuthentications=password
    -o PubkeyAuthentication=no
  )
  ssh_prefix=(sshpass -e)
  export SSHPASS="${SSH_PASSWORD}"
fi

echo "Promoting ${TARGET_LABEL} at ${SSH_USER}@${SSH_HOST}:${SSH_PORT}"
echo "Branch: ${BRANCH}"
echo "Remote root: ${REMOTE_ROOT}"

# Remote script: checkout + stop previous Api + nohup dotnet run
# Values expanded locally into a single remote bash -s invocation.
remote_env=(
  "REMOTE_ROOT=$(printf '%q' "${REMOTE_ROOT}")"
  "REPO_URL=$(printf '%q' "${REPO_URL}")"
  "BRANCH=$(printf '%q' "${BRANCH}")"
  "API_PROJECT_REL=$(printf '%q' "${API_PROJECT_REL}")"
  "DOTNET_CONFIGURATION=$(printf '%q' "${DOTNET_CONFIGURATION}")"
  "GIT_TOKEN=$(printf '%q' "${GIT_TOKEN}")"
)

"${ssh_prefix[@]}" ssh "${ssh_opts[@]}" "${SSH_USER}@${SSH_HOST}" \
  "env ${remote_env[*]} bash -s" <<'REMOTE'
set -euo pipefail

mkdir -p "${REMOTE_ROOT}"
cd "${REMOTE_ROOT}"

clone_url="${REPO_URL}"
if [[ -n "${GIT_TOKEN}" ]]; then
  # https://x-access-token:TOKEN@github.com/org/repo.git
  clone_url="$(printf '%s' "${REPO_URL}" | sed -E "s#https://#https://x-access-token:${GIT_TOKEN}@#")"
fi

if [[ ! -d .git ]]; then
  git clone "${clone_url}" .
else
  if [[ -n "${GIT_TOKEN}" ]]; then
    git remote set-url origin "${clone_url}"
  fi
  git fetch --all --prune
fi

git checkout --force "${BRANCH}"
git pull --ff-only origin "${BRANCH}" 2>/dev/null || git reset --hard "origin/${BRANCH}" 2>/dev/null || true

# Stop previous Api process started the same way (best-effort).
if [[ -f "${REMOTE_ROOT}/messenger-api.pid" ]]; then
  old_pid="$(cat "${REMOTE_ROOT}/messenger-api.pid" || true)"
  if [[ -n "${old_pid}" ]] && kill -0 "${old_pid}" 2>/dev/null; then
    kill "${old_pid}" 2>/dev/null || true
    sleep 2
    kill -9 "${old_pid}" 2>/dev/null || true
  fi
  rm -f "${REMOTE_ROOT}/messenger-api.pid"
fi
pkill -f "ShortP2P.MessengerServer.Api" 2>/dev/null || true
sleep 1

api_dir="${REMOTE_ROOT}/${API_PROJECT_REL}"
cd "${api_dir}"

dotnet restore
dotnet build -c "${DOTNET_CONFIGURATION}" --no-restore

# nohup: detach from SSH; stdout/stderr to files under REMOTE_ROOT (not the SSH TTY)
nohup dotnet run -c "${DOTNET_CONFIGURATION}" --no-build \
  >>"${REMOTE_ROOT}/messenger-api.out" \
  2>>"${REMOTE_ROOT}/messenger-api.err" &
echo $! >"${REMOTE_ROOT}/messenger-api.pid"

sleep 2
if ! kill -0 "$(cat "${REMOTE_ROOT}/messenger-api.pid")" 2>/dev/null; then
  echo "Api process failed to stay up; see ${REMOTE_ROOT}/messenger-api.err" >&2
  tail -n 50 "${REMOTE_ROOT}/messenger-api.err" >&2 || true
  exit 1
fi

echo "Started pid $(cat "${REMOTE_ROOT}/messenger-api.pid") from ${BRANCH}"
REMOTE

echo "Remote promote finished for ${TARGET_LABEL}."
if [[ -n "${API_BASE_URL}" ]]; then
  echo "Expected public Base URL: ${API_BASE_URL}"
fi
