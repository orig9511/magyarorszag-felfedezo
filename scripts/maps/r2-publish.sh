#!/usr/bin/env bash
# Owner-operated. The default does no AWS/R2 calls and never changes activation settings.
set +x
set -euo pipefail
ops=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
[[ $# == 3 || $# == 4 ]] || { echo 'Usage: r2-publish.sh staging|production setup|cors|upload <manifest for upload, otherwise -> [--apply]' >&2; exit 2; }
environment=$1 action=$2 manifest=$3
case "$environment" in
  staging) bucket=momap-tiles-staging; host=tiles.momap.online; site=https://momap.online ;;
  production) bucket=momap-tiles-production; host=tiles.momap.hu; site=https://momap.hu ;;
  *) exit 2 ;;
esac
case "$action" in
  upload) object=$(python3 "$ops/archive.py" verify "$manifest") ;;
  setup|cors) [[ $manifest == - ]] || exit 2 ;;
  *) exit 2 ;;
esac
printf '%s %s via %s\n' "$action" "$bucket" "$host"
if [[ $action == upload ]]; then printf '%s\n' "$object"; fi
[[ $# == 4 ]] || exit 0
[[ $4 == --apply ]] || exit 2
if [[ $environment == production && ${MOMAP_R2_PRODUCTION_APPROVAL:-} != "$bucket" ]]; then
  echo 'Production requires an explicit owner acknowledgement.' >&2
  exit 5
fi
: "${MOMAP_R2_ACCOUNT_ID:?Set the R2 account ID privately}"
[[ $MOMAP_R2_ACCOUNT_ID =~ ^[a-f0-9]{32}$ ]] || exit 2
s3=(aws --no-cli-pager --region auto --endpoint-url "https://$MOMAP_R2_ACCOUNT_ID.r2.cloudflarestorage.com" s3api)
case "$action" in
  setup)
    "${s3[@]}" create-bucket --bucket "$bucket"
    ;;
  cors)
    file=$(mktemp)
    trap 'rm -f -- "$file"' EXIT
    cat > "$file" <<JSON
{"CORSRules":[{"AllowedOrigins":["$site"],"AllowedMethods":["GET","HEAD"],"AllowedHeaders":["Range"],"ExposeHeaders":["Accept-Ranges","Content-Range","Content-Length","ETag","Cache-Control","CF-Cache-Status","Age"],"MaxAgeSeconds":3600}]}
JSON
    "${s3[@]}" put-bucket-cors --bucket "$bucket" --cors-configuration "file://$file"
    ;;
  upload)
    archive="$(dirname -- "$manifest")/${object##*/}"
    digest=${object##*/}; digest=${digest%.pmtiles}
    # The conditional write is mandatory. A failed condition or unsupported endpoint stays failed.
    "${s3[@]}" put-object --bucket "$bucket" --key "$object" --body "$archive" --if-none-match '*' \
      --content-type application/vnd.pmtiles --cache-control 'public, max-age=31536000, immutable, no-transform' \
      --metadata "sha256=$digest" >/dev/null
    python3 "$ops/archive.py" check-http "$manifest" --origin "https://$host" --site "$site" --full
    ;;
esac
