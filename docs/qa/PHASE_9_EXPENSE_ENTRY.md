# A group expense belongs to a single instruction

The fitted [cashbook](PHASE_9_DAILY_CASH.md) already supported literal cents and previews. The remaining failure occurred after editing. On 4a8cbfeb the button disabled correctly while typing, then the native number control evaluated the text on Enter or focus loss and enabled payment for a different sum.

| Keys in the control | Native amount after leaving | New authorization |
|---|---:|---|
| 17,356 or 17.356 | 17.36 | blocked |
| 40+20 | 60 | blocked |
| 1e2 | 100 | blocked |
| 6*8 | 48 | blocked |
| 25/2 | 12 | blocked |
| 100+0 | 100 | blocked |

The application accepts positive literal amounts that round-trip at cent precision. The editor keeps the normal numeric arrows and translates a decimal comma. A draft takes precedence over the underlying numeric widget, even if it is blank. On focus loss or Enter the widget may calculate a number internally. The client restores the draft, disables payment and explains the correction in text and to accessibility tools. A queued activation checks the draft again. A successful command consumes the purpose so repeating the activation cannot duplicate it. A new purpose can authorize a separate expense of the same size. A change of payer or loading a save clears unsent instructions. A language change alone preserves them. No save schema or previously recorded amounts changed.

## Evidence

- Native controls in fit320/typed-ru and standard-en confirmed all six reinterpretations in each locale. fit320b with --repeat posted two 17.35 debits under a single purpose. After fixing those two failures, fit322b reproduced a separate leak of the 17.35 draft and its purpose both across a group switch and across load.
- The 322 build passed 476 simulation tests including 23 ExpenseEntry assertions and 526 focused persistence tests. The final 323 change isolates the native form by payer and campaign. No simulator or storage method changed between those builds.
- Run phase9_cash_owner.gd with and without --restore in each locale. The four fit323 owner routes switch the payer using the selector or restore the original slot, check the cleared fields, activate an empty form and inspect the saved book for the missing charge. The four phase9_cash_input.gd routes preserve both decimal separators, preview and exactly one posted debit. The nine other routes repeat daily balances and shortfalls, low funds, both 69-posting histories, decision links, paid print and programme. All 17 passed.
- Run phase9_cash_draft.gd in both languages at 1280×720 with --large-ui and 1920×1080 at 100 percent. Add --switch to narrow RU and wide EN. An early driver reused the entry output names in fit323, so the four separate fit324 folders are authoritative for these drafts. Each route delivers the actual keys, asserts the text reached an editing field, alternates Enter with focus transfer, tries a stale activation, fixes the draft, presses twice and reopens the balance of 982.65 from 1000 with a single matching expense. Two language round trips occur before correction. See 01-invalid and 02-valid in each folder.
- This is protection for the ordinary expense action. Refunds, restrictions and idempotence of other instructions require their own evidence.
