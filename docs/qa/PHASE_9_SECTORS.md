# Two dates, two sectors and a paid first revision

The existing single-design menu searched newest first. After committing r1 with r2 in the workshop, opening the second sector silently offered r2. Both the normal and withdrawn extended runs caught it on the earlier client (fit25/earlier and fit25/withdrawn). Explicitly choosing a match could also expose the order of another match.

When the player pins a fixture the shortcut now follows that fixture only. An unpinned workshop keeps its earlier pending-order selection. When adding the same design, select its actual paid print. An explicit switch to a different revision or a different design remains possible. An already paid secondary order always reopens with the recorded work. No save transformation or new debit rules.

## Native results

Use isolated QA slots and the existing Godot scripts in tools/qa. Guidance26 denotes the local evidence directory guidance26. Each line is a separate process.

| Folder | Route and input | Result |
|---|---|---|
| earlier | phase8_second_sector_route.gd --older-source, RU 1280×720 | Save r1 and r2, buy r1, open second sector on r1, choose r2 and back, pay 40 for two more prints. Edit again, reload and play. Distinct holders 1+1. One second print issued and one retained. |
| withdrawn | same with --withdraw, EN 1920×1080 | Total 60 spent. Withdrawal issued zero, kept two secondary copies. The archive reports no refund. |
| standard | original two-sector route EN 1280×720 | Same second-sector 40 and 1+1 result on the single-version path. |
| dates | phase8_print_dates_route.gd EN 1920×1080 | Pin the second date. The first date hides the unrelated link. Re-select the second and check its actual fixture identifier. |
| late | same with --late RU 1280×720 | Passed the late case and checked one booking. |

Additional fit25 controls on the preceding client used phase8_project_outcomes_route.gd --wave-eight with and without --withdrawal. Both paid 88 for r1 with programme, retained 20 at zero participants and reopened. Results were Cancelled and NoHolders. The [first order and reduced run](PHASE_9_ORDER.md) separately cover defer before payment and comparison to the result. The filtered persistence run passed 137 cases. A clean solution build passed.

This covers a specific pair of sectors. Alternative seating strategies, refunds on other products, full matrix of weather and sparse or packed geometry and a single uninterrupted session from lesson through advanced editing remain separate checks.
