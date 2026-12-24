#!/usr/bin/env python3
"""Extract named, attributable MOMAP POIs from a checksum-pinned Geofabrik OSM PBF."""

import argparse
import hashlib
import json
from collections import Counter
from pathlib import Path

import osmium
import shapely
from shapely.geometry import Point, box

CITY_WINDOWS = {
    'Budapest': box(18.9, 47.32, 19.36, 47.65),
    'Debrecen': box(21.33, 47.36, 22.00, 47.72),
}
LIMITS = {'Budapest': 500, 'Debrecen': 300}
PRIORITY = {
    ('tourism', 'museum'): (0, 'attraction'), ('tourism', 'zoo'): (0, 'attraction'),
    ('tourism', 'viewpoint'): (0, 'nature'), ('historic', 'castle'): (0, 'attraction'),
    ('leisure', 'park'): (0, 'nature'), ('leisure', 'garden'): (0, 'nature'),
    ('amenity', 'theatre'): (0, 'attraction'), ('amenity', 'arts_centre'): (0, 'attraction'),
    ('leisure', 'water_park'): (0, 'attraction'), ('amenity', 'public_bath'): (0, 'attraction'),
    ('historic', 'monument'): (0, 'attraction'), ('historic', 'memorial'): (2, 'attraction'),
    ('historic', 'building'): (1, 'attraction'), ('amenity', 'place_of_worship'): (1, 'attraction'),
    ('tourism', 'attraction'): (1, 'attraction'), ('leisure', 'nature_reserve'): (0, 'nature'),
    ('leisure', 'recreation_ground'): (1, 'nature'), ('natural', 'peak'): (1, 'nature'),
}


def digest(file):
    with file.open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def name(tags):
    return ' '.join((tags.get('name:hu') or tags.get('name') or '').split())


# Even a co-tagged commercial venue must not enter the organic discovery feed.
PARTNER_AMENITIES = {'restaurant', 'cafe', 'fast_food', 'bar', 'pub', 'biergarten', 'food_court'}
PARTNER_TOURISM = {'hotel', 'hostel', 'guest_house', 'motel', 'apartment', 'chalet', 'camp_site', 'caravan_site'}


def classification(tags):
    if tags.get('amenity') in PARTNER_AMENITIES or tags.get('tourism') in PARTNER_TOURISM:
        return None
    return min((rank for (key, value), rank in PRIORITY.items() if tags.get(key) == value), default=None)


class Extractor(osmium.SimpleHandler):
    def __init__(self):
        super().__init__()
        self.factory = osmium.geom.WKBFactory()
        self.boundaries = {}
        self.settlements = {}
        self.candidates = {}
        self.bad_geometries = 0

    def candidate(self, kind, oid, title, rank, point):
        if not title or len(title) > 200 or not any(window.covers(point) for window in CITY_WINDOWS.values()):
            return
        self.candidates[f'{kind}/{oid}'] = (rank, title, point)

    def node(self, item):
        tags = item.tags
        title = name(tags) if len(tags) else ''
        if not title:
            return
        rank = classification(tags)
        city_node = title in CITY_WINDOWS and item.tags.get('place') in ('city', 'town')
        if not item.location.valid() or not (rank or city_node):
            return
        point = Point(item.location.lon, item.location.lat)
        if city_node and CITY_WINDOWS[title].covers(point):
            self.settlements[title] = (item.id, point)
        if rank:
            self.candidate('node', item.id, title, rank, point)

    def way(self, item):
        tags = item.tags
        title = name(tags) if len(tags) else ''
        rank = classification(tags) if title else None
        if not rank or not item.nodes:
            return
        center_node = item.nodes[len(item.nodes) // 2]
        if center_node.location.valid():
            self.candidate('way', item.id, title, rank, Point(center_node.lon, center_node.lat))

    def area(self, item):
        tags = item.tags
        title = name(tags)
        if not title:
            return
        rank = classification(tags)
        boundary = (not item.from_way() and title in CITY_WINDOWS and tags.get('boundary') == 'administrative'
                    and tags.get('admin_level') == {'Budapest': '6', 'Debrecen': '8'}[title])
        if not (boundary or (rank and title)):
            return
        try:
            geom = shapely.from_wkb(bytes.fromhex(self.factory.create_multipolygon(item)))
            if geom.is_empty or not geom.is_valid:
                raise ValueError('invalid polygon')
        except (RuntimeError, ValueError, shapely.errors.GEOSException):
            self.bad_geometries += 1
            return
        if boundary:
            if title in self.boundaries:
                raise ValueError(f'Multiple administrative boundaries for {title}')
            self.boundaries[title] = (item.orig_id(), geom)
        if rank:
            self.candidate('way' if item.from_way() else 'relation', item.orig_id(), title, rank,
                           geom.representative_point())

    def select(self):
        if set(self.boundaries) != CITY_WINDOWS.keys() or set(self.settlements) != CITY_WINDOWS.keys():
            raise ValueError(f'Missing administrative relation or city node: {list(self.boundaries)}, {list(self.settlements)}')
        counts = Counter()
        settlements = []
        for city, (oid, point) in sorted(self.settlements.items()):
            if not self.boundaries[city][1].covers(point):
                raise ValueError(f'City node is outside the administrative boundary: {city}')
            settlements.append({'city': city, 'externalId': f'node/{oid}', 'longitude': point.x, 'latitude': point.y})
        rows = []
        names = {}
        for external_id, ((priority, category), title, point) in sorted(self.candidates.items(), key=lambda row: (row[1][0], row[0])):
            for city, (_, boundary) in self.boundaries.items():
                if counts[city] >= LIMITS[city] or not boundary.covers(point):
                    continue
                key = (city, category, title.casefold())
                if any(point.distance(prior) <= 0.001 for prior in names.get(key, [])):
                    continue
                names.setdefault(key, []).append(point)
                counts[city] += 1
                rows.append(dict(externalId=external_id, name=title, category=category, city=city,
                                 longitude=point.x, latitude=point.y, url=f'https://www.openstreetmap.org/{external_id}'))
                break
        if not all(counts[city] for city in CITY_WINDOWS):
            raise ValueError('Inadequate coverage for the requested cities')
        return settlements, rows, dict(counts)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('pbf', type=Path)
    parser.add_argument('output', type=Path)
    parser.add_argument('--sha256', required=True)
    parser.add_argument('--version', required=True)
    args = parser.parse_args()
    if digest(args.pbf) != args.sha256.lower():
        parser.error('source SHA-256 mismatch')
    extractor = Extractor()
    extractor.apply_file(str(args.pbf), locations=True, idx='flex_mem', filters=[osmium.filter.KeyFilter('name', 'name:hu')])
    settlements, rows, counts = extractor.select()
    report = dict(sourceId='3e391bf4-ed4c-42d7-a406-7064857deb73', sourceVersion=args.version, sourceSha256=args.sha256, rows=rows,
                  settlements=settlements, relations={city: item[0] for city, item in extractor.boundaries.items()})
    with args.output.open('x', encoding='utf-8') as output:
        json.dump(report, output, ensure_ascii=False, indent=2)
        output.write('\n')
    print(json.dumps(dict(counts=counts, candidates=len(extractor.candidates), invalidGeometries=extractor.bad_geometries,
                          relations=report['relations'], batchSha256=digest(args.output))))


if __name__ == '__main__':
    main()
