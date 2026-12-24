#!/usr/bin/env bash
# Run only against a fresh, disposable local private-schema database with real county boundaries.
set -euo pipefail

if [[ $# != 4 || ${PGHOST:-} != "127.0.0.1" || ! ${PGDATABASE:-} =~ ^momap_test_[a-z0-9_]+$ ||
    ! ${PGPORT:-} =~ ^[0-9]+$ || ! ${PGUSER:-} =~ ^[a-zA-Z0-9_]+$ || -v PGPASSWORD ||
    ! -d ${Momap__DataEngine__SnapshotDirectory:-} ]]; then
  echo 'Usage: PGHOST=127.0.0.1 PGPORT=PORT PGUSER=USER PGDATABASE=momap_test_NAME Momap__DataEngine__SnapshotDirectory=EMPTY_DIR rehearse-poi-batch.sh DATAENGINE_DLL SOURCE_MANIFEST BATCH_JSON EVIDENCE_DIR' >&2
  exit 2
fi
dll=$1
source_manifest=$2
batch=$3
evidence=$4
mkdir -p "$evidence"
export ConnectionStrings__Momap="Host=127.0.0.1;Port=$PGPORT;Database=$PGDATABASE;Username=$PGUSER;Search Path=momap_staging,extensions"
export PGOPTIONS='-c search_path=momap_staging,extensions'
sql=(psql -X -v ON_ERROR_STOP=1 -At)
current=$("${sql[@]}" -c "SELECT current_schema(), (SELECT count(*) FROM pois), (SELECT count(*) FROM snapshot_versions)")
[[ "$current" == 'momap_staging|0|0' ]] || { echo "Expected a fresh private-schema test database." >&2; exit 2; }

source_hash=$(sha256sum "$source_manifest" | cut -d ' ' -f1)
batch_hash=$(sha256sum "$batch" | cut -d ' ' -f1)
run() { dotnet "$dll" poi-batch "$@" | tee "$evidence/$1-${3:0:8}.json"; }
run register "$source_manifest" "$source_hash"
run dry-run "$batch" "$batch_hash"
count=$(jq -er '.added | select(. > 0)' "$evidence/dry-run-${batch_hash:0:8}.json")
[[ $("${sql[@]}" -c "SELECT count(*) FROM pois") == 0 ]]
run stage "$batch" "$batch_hash"
jq -e --argjson count "$count" '.added == $count and .published == 0' "$evidence/stage-${batch_hash:0:8}.json" >/dev/null
mv "$evidence/stage-${batch_hash:0:8}.json" "$evidence/stage-first.json"
run stage "$batch" "$batch_hash"
jq -e --argjson count "$count" '.added == 0 and .unchanged == $count' "$evidence/stage-${batch_hash:0:8}.json" >/dev/null
[[ $("${sql[@]}" -c "SELECT count(*) FROM pois WHERE lifecycle_status = 'published'") == 0 ]]
run publish "$batch" "$batch_hash"
publish_report="$evidence/publish-${batch_hash:0:8}.json"
jq -e --argjson count "$count" '.published == $count and .previousSnapshot != null and .snapshot != null' "$publish_report" >/dev/null
baseline=$(jq -er '.previousSnapshot' "$publish_report")
latest=$("${sql[@]}" -c "SELECT id FROM snapshot_versions WHERE state = 'published'")
[[ $("${sql[@]}" -c "SELECT count(*) FROM pois WHERE lifecycle_status = 'published'") == "$count" ]]
[[ $("${sql[@]}" -c "SELECT count(*) FROM snapshot_items WHERE entity_kind = 'poi' AND snapshot_id = '$latest'") == "$count" ]]
mv "$publish_report" "$evidence/publish-first.json"
run publish "$batch" "$batch_hash"
jq -e --argjson count "$count" '.published == 0 and .unchanged == $count and .snapshot == null' "$publish_report" >/dev/null
[[ $("${sql[@]}" -c "SELECT id FROM snapshot_versions WHERE state = 'published'") == "$latest" ]]
dotnet "$dll" poi-batch rollback "$baseline" --apply | tee "$evidence/rollback-baseline.json"
[[ $("${sql[@]}" -c "SELECT id FROM snapshot_versions WHERE state = 'published'") == "$baseline" ]]
dotnet "$dll" poi-batch rollback "$latest" --apply | tee "$evidence/rollback-forward.json"
[[ $("${sql[@]}" -c "SELECT id FROM snapshot_versions WHERE state = 'published'") == "$latest" ]]
"${sql[@]}" -c "SELECT s.name, count(*) FROM pois AS p JOIN settlements AS s ON s.id=p.settlement_id GROUP BY s.name ORDER BY s.name" | tee "$evidence/published-by-city.txt"
printf 'PASS: %s POIs, immutable snapshot round trip\n' "$count"
