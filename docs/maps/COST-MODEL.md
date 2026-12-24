# Monthly map delivery model

USD list prices checked against official R2 Standard pricing on 2026-12-23. Included monthly allowance is 10 GB-month, 1 million Class A writes/list operations and 10 million Class B read operations. Above the allowance, model $0.015 per GB-month, $4.50 per million Class A and $0.36 per million Class B. R2 internet egress is free. Allowances apply at account scope and pricing may change.

Three 331,865,426-byte archives cost approximately **0.996 GB-month** of storage when retained all month. The national candidate fits below Cloudflare Free's 512 MB per-object caching limit. z13 and z14 projections exceed it for this envelope. An object under the cap can still miss cache or produce read amplification. Treat only dashboard-measured R2 operations as billable. Small static glyphs are on Pages. Include the optional full glyph mirror at about 6.24 MB if moving it to R2.

The following estimates are for direct custom-domain delivery. Each estimated origin fetch counts as one Class B operation, which is an assumption. Browser requests include directory and tile requests and vary with device, navigation and overzoom. The calculations assume one monthly upload, a verification read, a few listing and metadata operations, three releases retained, and no competing account usage.

| Sessions per month | Conservative 90 ranges, 0% shared hits | Expected 30 ranges, 60% hits | Optimized 20 ranges, 80% hits |
| ---: | ---: | ---: | ---: |
| 1,000 | 90k reads / $0 | 12k / $0 | 4k / $0 |
| 10,000 | 0.90M / $0 | 0.12M / $0 | 0.04M / $0 |
| 50,000 | 4.50M / $0 | 0.60M / $0 | 0.20M / $0 |
| 100,000 | 9.00M / $0 | 1.20M / $0 | 0.40M / $0 |
| 500,000 | 45M / $12.60 | 6M / $0 | 2M / $0 |
| 1,000,000 | 90M / $28.80 | 12M / $0.72 | 4M / $0 |

The assumed free-read crossover is approximately 111,000, 833,000, and 2.5 million sessions, respectively. If edge range behavior is worse than modeled, the conservative column remains a starting risk budget rather than a hard ceiling. Allowance can be consumed sooner by other account buckets. At one million sessions a Worker invoked for every modeled range would add 20–90 million invocations before considering CPU. The free-tier Worker is capped at 100,000 requests per day. The paid plan has a base subscription and separate usage limits, so the baseline uses no Worker.

Compare matching ranges from the same PoP and repeat from another PoP. Check CF-Cache-Status, Age, 206 and actual origin counts. Monitor error rates, cache misses, retained storage and project spending. Use billing notifications where available. Review trends before increasing zoom or changing retention. A monthly release is the default. Weekly refresh would increase operational verification and uploaded versions with little change to archetypal roads or water for staging. Keep the active release and two predecessors if space permits.

[R2 pricing](https://developers.cloudflare.com/r2/pricing/) · [Cloudflare cache behavior](https://developers.cloudflare.com/cache/concepts/default-cache-behavior/) · [Workers pricing](https://developers.cloudflare.com/workers/platform/pricing/) · [Workers limits](https://developers.cloudflare.com/workers/platform/limits/)
