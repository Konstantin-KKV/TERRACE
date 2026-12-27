# V304 · People in our history

P8-449. The members-only annual now keeps a private retrospective even when someone is no longer nominated in the selected year. It reads settled yearbook work, delivered editorial credit, teaching and curatorship, up to the volume's cutoff. Reuse the service register's three distinct working days spanning at least 365 days, with at least one contribution beyond travel. Being elected, showing up once or winning a nomination adds no artificial fame. Display qualifying fictional people alphabetically. The sources identify who did what, and when. A change of roster cannot move authorship to someone else.

## Evidence

- StandHandoverTests.Biographies.cs uses real cultural evenings in 2026, 2048, 2061 and 2067. No profile after only the first two. No future student's name in the 2061 volume. Teach or decline on 3 October 2067, round-trip the world and compare. Only the teaching branch credits Aida Karimova for teaching Veronika Nazarova. Same-day work and teaching count as a single working date. 47 related persistence cases passed in bio687, including the two new cases. Build 687 clean.
- Generate tutor.json and declined.json via TERRACE_QA_HANDOVER_OUT and filter Group_biography_needs_work. Run phase8_biographies.gd --capacity, adding --declined on the second save. Four native routes in studio687 passed. The public view omits the private roll. The two language versions show the 2026–2067 span and open the exact teaching receipt or earlier project. Yearbook and role menus are selected by signals, navigation and source links by native clicks.
- A biography is an index of sources, not permission to publish someone's memories. Interviews, versions of testimony and contested interpretation require separate consent and evidence.
