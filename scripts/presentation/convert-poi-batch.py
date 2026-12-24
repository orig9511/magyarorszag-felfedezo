#!/usr/bin/env python3
"""Convert a reviewed CSV or RFC 7946 Point FeatureCollection into a MOMAP offline batch."""

import argparse
import csv
import hashlib
import json
from pathlib import Path
from uuid import UUID


def rows(content, format_name):
    if format_name == '.csv':
        for row in csv.DictReader(content.splitlines()):
            yield {**row, 'longitude': float(row['longitude']), 'latitude': float(row['latitude'])}
        return

    document = json.loads(content)
    if document.get('type') != 'FeatureCollection' or 'crs' in document:
        raise ValueError('Expected RFC 7946 FeatureCollection without a custom CRS')
    for feature in document['features']:
        geometry = feature['geometry']
        if geometry['type'] != 'Point' or len(geometry['coordinates']) != 2:
            raise ValueError('Only explicit two-dimensional longitude/latitude points are accepted')
        longitude, latitude = geometry['coordinates']
        yield {**feature['properties'], 'longitude': longitude, 'latitude': latitude}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('source', type=Path)
    parser.add_argument('batch', type=Path)
    parser.add_argument('--source-id', type=UUID, required=True)
    parser.add_argument('--source-version', required=True)
    parser.add_argument('--settlements', type=Path)
    args = parser.parse_args()
    if args.source.suffix.lower() not in ('.csv', '.geojson'):
        parser.error('Expected .csv or .geojson')
    if args.source.stat().st_size > 8 * 1024 * 1024:
        parser.error('Split sources larger than 8 MiB into reviewed batches')
    source = args.source.read_bytes()
    places = []
    for row in rows(source.decode('utf-8-sig'), args.source.suffix.lower()):
        places.append({key: row.get(key) or None if key == 'city' else row[key]
                       for key in ('externalId', 'name', 'category', 'city', 'longitude', 'latitude', 'url')})
        if len(places) > 2000:
            parser.error('Limit each batch to 2000 records')
    if not places:
        parser.error('The source has no points')
    settlements = json.loads(args.settlements.read_text(encoding='utf-8')) if args.settlements else []
    output = dict(sourceId=str(args.source_id), sourceVersion=args.source_version,
                  sourceSha256=hashlib.sha256(source).hexdigest(), rows=places, settlements=settlements)
    text = json.dumps(output, ensure_ascii=False, allow_nan=False, sort_keys=True) + '\n'
    with args.batch.open('x', encoding='utf-8', newline='\n') as stream:
        stream.write(text)
    print(hashlib.sha256(text.encode()).hexdigest())


if __name__ == '__main__':
    main()
