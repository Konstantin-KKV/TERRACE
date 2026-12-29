# C01 · Reversible group choice

The existing register remains the authority for playable starts. A suggestion samples uniformly from other visible groups in the current query, without advancing a campaign generator. Each suggestion can be undone. Browsing to a different row or changing the query clears the local stack. No choice or suggestion is available for an empty list. A single result can be chosen directly. Escape discards the panel and its suggestions. Only the existing confirmation changes the menu selection and only New Campaign starts play.

## Checks

- 25 passing persistence and circuit tests including shortlists with no, one or several matches, selection and query boundaries, unchanged campaign output. The first test incorrectly assumed Niš had one group. The unique case now uses an actual singleton alias.
- Run `tools/qa/phase9_shortlist.gd` with private slots, RU at 1280×720 with 125% UI and EN at 1920×1080 with standard UI. Both use a pointer and a keyboard in the modal. Search for nonsense, then Sao Paulo. Check two of forty entries. Suggest, undo, suggest, close via Escape, reopen, repeat, choose Trama Livre and start. Check no slot created before New, confirm seed 99, day two and selected group, reload and compare. Both manual files had SHA-256 `5ccc42edcaf3948ad61bb40e7ccc87bff24487d98cef806413d5b5661432d551`. Earlier test input incorrectly used panel coordinates for a root-window pointer event.
- Replayed the existing circuit route through Niš in Russian and Dresden in English, including map switching, saving and continuing.
- Evidence under `short17d/{ru,en,nis,dresden}`. This verifies the register flow. Mode guidance, player background and goal clarity remain separate checks.
