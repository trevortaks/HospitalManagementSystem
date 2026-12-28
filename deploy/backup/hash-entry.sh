#!/usr/bin/env bash
# Called by tar for each file in an archive, with its content on stdin and its name in TAR_FILENAME.
set -euo pipefail
hash=$(sha256sum)
printf 'file\t%s\t%s\n' "${hash%% *}" "${TAR_FILENAME@Q}"
