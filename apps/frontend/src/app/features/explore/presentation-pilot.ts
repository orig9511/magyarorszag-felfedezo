// Staging-only, explicit presentation data; never canonical data or a live source approval.
import type { Poi } from '../../core/services/poi.service';
import type { Event as AppEvent } from '../../core/services/event.service';

export function presentationEnabled(hostname: string, search: string): boolean {
  const host = hostname.toLowerCase();
  const staging = host === 'momap.online' || host === 'momap-staging.pages.dev' ||
    host.endsWith('.momap-staging.pages.dev');
  return staging && new URLSearchParams(search).get('live') !== '1';
}

export const presentationPois: Poi[] = [
  {
    "id": "presentation-Q11819",
    "name": "Országház",
    "category": "attraction",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.045556,
        47.506944
      ]
    },
    "source": "Wikidata",
    "sourceUrl": "https://www.wikidata.org/wiki/Q11819",
    "attribution": "Wikidata – CC0 (helynév és koordináta)",
    "sponsored": false
  },
  {
    "id": "presentation-Q493117",
    "name": "Halászbástya",
    "category": "attraction",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.034694,
        47.502194
      ]
    },
    "source": "Wikidata",
    "sourceUrl": "https://www.wikidata.org/wiki/Q493117",
    "attribution": "Wikidata – CC0 (helynév és koordináta)",
    "sponsored": false
  },
  {
    "id": "presentation-Q299973",
    "name": "Hősök tere",
    "category": "attraction",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.078111,
        47.515306
      ]
    },
    "source": "Wikidata",
    "sourceUrl": "https://www.wikidata.org/wiki/Q299973",
    "attribution": "Wikidata – CC0 (helynév és koordináta)",
    "sponsored": false
  },
  {
    "id": "presentation-Q11811674",
    "name": "Szent István park",
    "category": "nature",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.05,
        47.52
      ]
    },
    "source": "Wikidata",
    "sourceUrl": "https://www.wikidata.org/wiki/Q11811674",
    "attribution": "Wikidata – CC0 (helynév és koordináta)",
    "sponsored": false
  },
  {
    "id": "presentation-Q108325313",
    "name": "Magyar Zene Háza",
    "category": "attraction",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.081858,
        47.512635
      ]
    },
    "source": "Wikidata",
    "sourceUrl": "https://www.wikidata.org/wiki/Q108325313",
    "attribution": "Wikidata – CC0 (helynév és koordináta)",
    "sponsored": false
  },
  {
    "id": "presentation-Q1000452",
    "name": "Margitszigeti ferences kolostorrom",
    "category": "attraction",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.05,
        47.518889
      ]
    },
    "source": "Wikidata",
    "sourceUrl": "https://www.wikidata.org/wiki/Q1000452",
    "attribution": "Wikidata – CC0 (helynév és koordináta)",
    "sponsored": false
  },
  {
    "id": "presentation-Q577122",
    "name": "Gellért-hegy",
    "category": "nature",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.045833,
        47.486389
      ]
    },
    "source": "Wikidata",
    "sourceUrl": "https://www.wikidata.org/wiki/Q577122",
    "attribution": "Wikidata – CC0 (helynév és koordináta)",
    "sponsored": false
  },
  {
    "id": "presentation-Q105419222",
    "name": "Jáki kápolna",
    "category": "attraction",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.082778,
        47.515556
      ]
    },
    "source": "Wikidata",
    "sourceUrl": "https://www.wikidata.org/wiki/Q105419222",
    "attribution": "Wikidata – CC0 (helynév és koordináta)",
    "sponsored": false
  },
  {
    "id": "presentation-buda-castle",
    "name": "Budavári Palota",
    "category": "attraction",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.039722,
        47.496111
      ]
    },
    "source": "Wikidata",
    "sourceUrl": "https://www.wikidata.org/wiki/Wikidata:WikiProject_World_Heritage/lists/World",
    "attribution": "Wikidata – CC0 (helynév és koordináta)",
    "sponsored": false
  },
  {
    "id": "presentation-Q736465",
    "name": "Déri Múzeum",
    "category": "attraction",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.62,
        47.53
      ]
    },
    "source": "Wikidata",
    "sourceUrl": "https://www.wikidata.org/wiki/Q736465",
    "attribution": "Wikidata – CC0 (helynév és koordináta)",
    "sponsored": false
  },
  {
    "id": "presentation-Q897459",
    "name": "Református Nagytemplom",
    "category": "attraction",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.623947,
        47.531894
      ]
    },
    "source": "Wikidata",
    "sourceUrl": "https://www.wikidata.org/wiki/Q897459",
    "attribution": "Wikidata – CC0 (helynév és koordináta)",
    "sponsored": false
  },
  {
    "id": "presentation-Q903080",
    "name": "Nagyerdő természetvédelmi terület",
    "category": "nature",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.633331,
        47.566669
      ]
    },
    "source": "Wikidata",
    "sourceUrl": "https://www.wikidata.org/wiki/Q903080",
    "attribution": "Wikidata – CC0 (helynév és koordináta)",
    "sponsored": false
  },
  {
    "id": "presentation-Q1214829",
    "name": "Nagyerdei Stadion",
    "category": "attraction",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.633333,
        47.553889
      ]
    },
    "source": "Wikidata",
    "sourceUrl": "https://www.wikidata.org/wiki/Q1214829",
    "attribution": "Wikidata – CC0 (helynév és koordináta)",
    "sponsored": false
  },
  {
    "id": "presentation-Q903092",
    "name": "Debreceni Egyetem főépülete",
    "category": "attraction",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.621389,
        47.553889
      ]
    },
    "source": "Wikidata",
    "sourceUrl": "https://www.wikidata.org/wiki/Q903092",
    "attribution": "Wikidata – CC0 (helynév és koordináta)",
    "sponsored": false
  },
  {
    "id": "presentation-Q903085",
    "name": "Református Kollégium",
    "category": "attraction",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.623611,
        47.533611
      ]
    },
    "source": "Wikidata",
    "sourceUrl": "https://www.wikidata.org/wiki/Q903085",
    "attribution": "Wikidata – CC0 (helynév és koordináta)",
    "sponsored": false
  },
  {
    "id": "presentation-Q1119518",
    "name": "Kossuth tér",
    "category": "attraction",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.624444,
        47.531389
      ]
    },
    "source": "Wikidata",
    "sourceUrl": "https://www.wikidata.org/wiki/Q1119518",
    "attribution": "Wikidata – CC0 (helynév és koordináta)",
    "sponsored": false
  }
];

// Limited factual metadata from the 2026-12-24 editorial candidate manifest.
// Event/source availability and venue accuracy are still under review.
export const presentationEventCandidates: AppEvent[] = [
  {
    "id": "presentation-editorial-2026-12-24-bp-takacs",
    "title": "Takács Nikolas",
    "category": "event",
    "startTime": "2026-12-27T20:00:00+01:00",
    "endTime": null,
    "venue": "Müpa",
    "settlement": "Budapest",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.07167,
        47.46944
      ]
    },
    "sourceUrl": "https://mupa.hu/index.php",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-bp-teli-zaj",
    "title": "Téli Zaj 2026",
    "category": "event",
    "startTime": "2026-12-27T17:30:00+01:00",
    "endTime": null,
    "venue": "Dürer Kert",
    "settlement": "Budapest",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.05738,
        47.460021
      ]
    },
    "sourceUrl": "https://www.durerkert.com/event/teli_zaj_2027",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-bp-killakikitt",
    "title": "KILLAKIKITT X NKS – Brigád jubileumi turné",
    "category": "event",
    "startTime": "2026-12-28T18:00:00+01:00",
    "endTime": null,
    "venue": "Dürer Kert",
    "settlement": "Budapest",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.05738,
        47.460021
      ]
    },
    "sourceUrl": "https://www.durerkert.com/event/brigad_10_eves_jubileumi_turne_killakikitt_nks_2026",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-bp-tribute",
    "title": "Dürer Tribute Karácsony",
    "category": "event",
    "startTime": "2026-12-28T19:30:00+01:00",
    "endTime": null,
    "venue": "Dürer Kert",
    "settlement": "Budapest",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.05738,
        47.460021
      ]
    },
    "sourceUrl": "https://www.durerkert.com/events",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-bp-aurevoir",
    "title": "aurevoir. – antológia",
    "category": "event",
    "startTime": "2026-12-29T20:00:00+01:00",
    "endTime": null,
    "venue": "Müpa",
    "settlement": "Budapest",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.07167,
        47.46944
      ]
    },
    "sourceUrl": "https://mupa.hu/index.php",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-bp-naturally7",
    "title": "Naturally 7",
    "category": "event",
    "startTime": "2026-12-30T20:00:00+01:00",
    "endTime": null,
    "venue": "Müpa",
    "settlement": "Budapest",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.07167,
        47.46944
      ]
    },
    "sourceUrl": "https://mupa.hu/index.php",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-bp-esti-kornel",
    "title": "Esti Kornél 20",
    "category": "event",
    "startTime": "2026-12-30T19:00:00+01:00",
    "endTime": null,
    "venue": "Dürer Kert",
    "settlement": "Budapest",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.05738,
        47.460021
      ]
    },
    "sourceUrl": "https://www.durerkert.com/events",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-bp-beethoven9",
    "title": "Újév az Operában – Beethoven 9.",
    "category": "event",
    "startTime": "2027-01-01T20:00:00+01:00",
    "endTime": null,
    "venue": "Magyar Állami Operaház",
    "settlement": "Budapest",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.05806,
        47.50278
      ]
    },
    "sourceUrl": "https://www.opera.hu/hu/musor/2026-2027/ujev-az-operaban-beethoven-9/magyar-allami-operahaz-2027-01-01-2000/",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-bp-vivo",
    "title": "Pécsi Balett: VIVO",
    "category": "event",
    "startTime": "2027-01-09T19:00:00+01:00",
    "endTime": null,
    "venue": "Müpa",
    "settlement": "Budapest",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.07167,
        47.46944
      ]
    },
    "sourceUrl": "https://mupa.hu/index.php",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-bp-dohnanyi",
    "title": "Újévi koncert a Budafoki Dohnányi Zenekarral",
    "category": "event",
    "startTime": "2027-01-10T19:30:00+01:00",
    "endTime": null,
    "venue": "Müpa",
    "settlement": "Budapest",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.07167,
        47.46944
      ]
    },
    "sourceUrl": "https://mupa.hu/program/komolyzene-opera-szinhaz/ujevi-koncert-a-budafoki-dohnanyi-zenekarral-2027-01-10_19-30-bbnh",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-bp-dragoman",
    "title": "Az irodalom íze – Dragomán György",
    "category": "event",
    "startTime": "2027-01-11T19:00:00+01:00",
    "endTime": null,
    "venue": "Müpa",
    "settlement": "Budapest",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.07167,
        47.46944
      ]
    },
    "sourceUrl": "https://mupa.hu/index.php",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-bp-bfz",
    "title": "Budapesti Fesztiválzenekar",
    "category": "event",
    "startTime": "2027-01-13T19:45:00+01:00",
    "endTime": null,
    "venue": "Müpa",
    "settlement": "Budapest",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.07167,
        47.46944
      ]
    },
    "sourceUrl": "https://mupa.hu/index.php/program/komolyzene-opera-szinhaz/budapesti-fesztivalzenekar-2027-01-13_19-45-bbnh",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-bp-verdi",
    "title": "Verdi-gála Anna Netrebkóval",
    "category": "event",
    "startTime": "2027-01-15T19:00:00+01:00",
    "endTime": null,
    "venue": "Magyar Állami Operaház",
    "settlement": "Budapest",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.05806,
        47.50278
      ]
    },
    "sourceUrl": "https://www.digitar.opera.hu/hu/musor/2026-2027/verdi-gala-anna-netrebkoval/magyar-allami-operahaz-2027-01-15-1900/",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-bp-nepzene",
    "title": "A népzene ünnepe – Sebő örök",
    "category": "event",
    "startTime": "2027-01-17T19:30:00+01:00",
    "endTime": null,
    "venue": "Müpa",
    "settlement": "Budapest",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.07167,
        47.46944
      ]
    },
    "sourceUrl": "https://mupa.hu/index.php",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-bp-iti",
    "title": "Intim Torna Illegál, Néked",
    "category": "event",
    "startTime": "2027-01-29T19:30:00+01:00",
    "endTime": null,
    "venue": "A38 Hajó",
    "settlement": "Budapest",
    "countyId": "134f89b45de728cf31e2cbd97ea781d0",
    "location": {
      "type": "Point",
      "coordinates": [
        19.06292,
        47.476528
      ]
    },
    "sourceUrl": "https://www.a38.hu/hu/program/intim-torna-illegal-32651",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-de-neoton",
    "title": "Neoton Família Sztárjai",
    "category": "event",
    "startTime": "2026-12-26T19:00:00+01:00",
    "endTime": null,
    "venue": "Kölcsey Központ",
    "settlement": "Debrecen",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.6216,
        47.5339
      ]
    },
    "sourceUrl": "https://www.jegy.hu/venue/debrecen-kolcsey-kozpont-nagyterem",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-de-kokeny",
    "title": "Kökény Attila és Rakonczai Viktor – karácsonyi nagykoncert",
    "category": "event",
    "startTime": "2026-12-27T19:00:00+01:00",
    "endTime": null,
    "venue": "Kölcsey Központ",
    "settlement": "Debrecen",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.6216,
        47.5339
      ]
    },
    "sourceUrl": "https://www.jegy.hu/venue/debrecen-kolcsey-kozpont-nagyterem",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-de-100-tagu",
    "title": "100 Tagú Cigányzenekar ünnepi koncertje",
    "category": "event",
    "startTime": "2026-12-28T19:00:00+01:00",
    "endTime": null,
    "venue": "Kölcsey Központ",
    "settlement": "Debrecen",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.6216,
        47.5339
      ]
    },
    "sourceUrl": "https://www.jegy.hu/venue/debrecen-kolcsey-kozpont-nagyterem",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-de-ujevi",
    "title": "A Kodály Filharmónia újévi koncertje",
    "category": "event",
    "startTime": "2027-01-01T16:00:00+01:00",
    "endTime": null,
    "venue": "Református Nagytemplom",
    "settlement": "Debrecen",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.62431,
        47.53205
      ]
    },
    "sourceUrl": "https://www.kodalyfilharmonia.hu/hangversenynaptar/elonezet/580/a-kodaly-filharmonia-ujevi-koncertje",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-de-korus",
    "title": "Vendégségben a Kodály Kórusnál",
    "category": "event",
    "startTime": "2027-01-09T19:00:00+01:00",
    "endTime": null,
    "venue": "Debreceni Egyetem, Aula",
    "settlement": "Debrecen",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.6214756,
        47.5535039
      ]
    },
    "sourceUrl": "https://www.kodalyfilharmonia.hu/hangversenynaptar/elonezet/608/vendegsegben-a-kodaly-korusnal",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-de-gospel",
    "title": "Újévköszöntő örömkoncert – The Original Golden Voices of Gospel",
    "category": "event",
    "startTime": "2027-01-11T19:00:00+01:00",
    "endTime": null,
    "venue": "Református Nagytemplom",
    "settlement": "Debrecen",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.62431,
        47.53205
      ]
    },
    "sourceUrl": "https://www.jegy.hu/program/ujevkoszonto-oromkoncert-the-original-golden-voices-of-gospel-178451",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-de-diotoro",
    "title": "Csajkovszkij: A Diótörő",
    "category": "event",
    "startTime": "2027-01-13T18:00:00+01:00",
    "endTime": null,
    "venue": "Főnix Aréna",
    "settlement": "Debrecen",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.6427,
        47.5457
      ]
    },
    "sourceUrl": "https://www.kodalyfilharmonia.hu/hangversenynaptar/elonezet/617/csajkovszkij-a-diotoro",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-de-hollywood",
    "title": "Hollywood – Gradient Kortárs Balett Debrecen",
    "category": "event",
    "startTime": "2027-01-15T19:00:00+01:00",
    "endTime": null,
    "venue": "Csokonai Fórum",
    "settlement": "Debrecen",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.628453,
        47.5332
      ]
    },
    "sourceUrl": "https://csokonaiszinhaz.hu/eloadasok/hollywood-gradient-kortars-balett-debrecen/",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-de-ranki",
    "title": "Ránki és Stravinsky",
    "category": "event",
    "startTime": "2027-01-19T19:00:00+01:00",
    "endTime": null,
    "venue": "Kölcsey Központ",
    "settlement": "Debrecen",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.6216,
        47.5339
      ]
    },
    "sourceUrl": "https://www.kodalyfilharmonia.hu/hangversenynaptar/elonezet/587/ranki-es-stravinsky",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-de-rend",
    "title": "Rend és ragyogás",
    "category": "event",
    "startTime": "2027-01-22T19:00:00+01:00",
    "endTime": null,
    "venue": "Egyetemi Templom",
    "settlement": "Debrecen",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.62266,
        47.55406
      ]
    },
    "sourceUrl": "https://www.kodalyfilharmonia.hu/hangversenynaptar/elonezet/609/rend-es-ragyogas",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-de-hostenor",
    "title": "Ken Ludwig: A hőstenor",
    "category": "event",
    "startTime": "2027-01-23T19:00:00+01:00",
    "endTime": null,
    "venue": "Csokonai Fórum",
    "settlement": "Debrecen",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.628453,
        47.5332
      ]
    },
    "sourceUrl": "https://csokonaiszinhaz.hu/eloadasok/ken-ludwig-a-hostenor/",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-de-regi",
    "title": "Régi idők kedvencei",
    "category": "event",
    "startTime": "2027-01-28T19:00:00+01:00",
    "endTime": null,
    "venue": "Egyetemi Templom",
    "settlement": "Debrecen",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.62266,
        47.55406
      ]
    },
    "sourceUrl": "https://www.kodalyfilharmonia.hu/hangversenynaptar/elonezet/603/regi-idok-kedvencei",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-de-westside",
    "title": "Leonard Bernstein: West Side Story",
    "category": "event",
    "startTime": "2027-01-29T19:00:00+01:00",
    "endTime": null,
    "venue": "Csokonai Teátrum",
    "settlement": "Debrecen",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.6281,
        47.5296
      ]
    },
    "sourceUrl": "https://csokonaiszinhaz.hu/eloadasok/leonard-bernstein-west-side-story/",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-de-boganyi",
    "title": "Bogányi Gergely szólóestje",
    "category": "event",
    "startTime": "2027-02-02T19:00:00+01:00",
    "endTime": null,
    "venue": "Kölcsey Központ",
    "settlement": "Debrecen",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.6216,
        47.5339
      ]
    },
    "sourceUrl": "https://www.kodalyfilharmonia.hu/hangversenynaptar/elonezet/591/boganyi-gergely-szoloestje",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  },
  {
    "id": "presentation-editorial-2026-12-24-de-beethoven",
    "title": "Beethoven 200",
    "category": "event",
    "startTime": "2027-02-16T19:00:00+01:00",
    "endTime": null,
    "venue": "Kölcsey Központ",
    "settlement": "Debrecen",
    "countyId": "9e68de10c5f79c18f169e2f521c343fb",
    "location": {
      "type": "Point",
      "coordinates": [
        21.6216,
        47.5339
      ]
    },
    "sourceUrl": "https://www.kodalyfilharmonia.hu/hangversenynaptar/elonezet/592/beethoven-200",
    "status": "candidate",
    "sponsored": false,
    "createdAt": "2026-12-24",
    "updatedAt": "2026-12-24"
  }
];

export function presentationEvents(options: { dateFrom?: string; dateTo?: string }, now = new Date()): AppEvent[] {
  return presentationEventCandidates.filter(event => {
    const day = event.startTime.slice(0, 10);
    return Date.parse(event.startTime) >= now.getTime() &&
      (!options.dateFrom || day >= options.dateFrom) && (!options.dateTo || day <= options.dateTo);
  });
}

// Initial geographic extent for presentation while the renderer is initializing or unavailable.
export function presentationCityBounds(city: string) {
  if (city === 'budapest') return { minLng: 19.01, maxLng: 19.11, minLat: 47.44, maxLat: 47.54, zoom: 11 };
  if (city === 'debrecen') return { minLng: 21.60, maxLng: 21.67, minLat: 47.51, maxLat: 47.59, zoom: 11 };
  return undefined;
}
