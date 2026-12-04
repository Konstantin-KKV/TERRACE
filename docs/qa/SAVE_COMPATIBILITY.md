# Save compatibility

Standard and extended campaigns retain their earlier formats where their state permits it. Campaigns with printed issues use v18 and preserve the organization, publication date, text, run, payment and linked internal history. Loading validates the identity, audience, related payment and minimum issue interval. A legacy campaign starts with no printed issues.

Campaigns with recorded headquarters decisions use v19. The loader checks active and closed tenancies, dated charges, matching internal records and cash entries. Older campaigns stay informal and accrue no room charges until a lease is signed.

The slot screen can read a bounded sidecar only when it matches the main save file. Missing, stale or corrupt summaries fall back to the existing save reader. The authoritative campaign stays in the primary JSON. Presentation preferences live separately.


Campaigns with a restored banner use v20. The restored condition, appearance history, expense and private restoration receipt survive reopening. The loader rejects missing or mismatched receipts.

Large slots can store that same JSON snapshot in a gzip stream. Current builds detect the encoding from the file header. Smaller slots and existing files continue to use JSON. Builds predating gzip support can open plain saves from a supported snapshot version. They cannot open a gzip slot, even if its snapshot uses an older version.


A combined regression opens a compact Norhaven slot with a rented room, printed issue and restored banner. Both the original and reopened worlds advance for four years and serialize to identical snapshots.
