# Phase 3 Terrace Culture

## Stand designs, physical banners, and passports

The fictional pilot has two editable sectors in the Red Stars home stand. The lower block is 4 × 12 cells with room for eight participants. The centre section is 6 × 16 with room for twenty. An organization can save designs with up to eight layers of text, flags, cards, fabric, and shapes. The editor uses the same geometry and estimates as matchday planning. Material and area set the cost, while visible coverage, layer types, and lettering affect the preparation and participant requirements. Cultural-work skill contributes to the estimated quality.

Saving a design creates an asset or appends a numbered revision. Confirming a choreography copies the selected revision, pattern, cost, preparation, capacity, and estimated quality. Edits to the asset leave that commitment intact. The original flag and card presets remain available. On matchday the actual roster affects attendance and quality. A joint design reserves a place for an available partner before filling the remaining sector places.

A physical banner has a separate owner, maker, slogan, material, size, creation payment, condition, and provenance trail. Making it charges once. It can be booked for more than one eligible fixture with a confirmed matchday plan. Carriers come from that plan's recorded attendance. At each successful appearance the banner accumulates wear and records the venue. First appearances, first away trips, and complete choreographies are notable. Retirement preserves the archive.

A passport stamp records actual attendance on a resolved matchday plan, with the ground and city copied from that match. Each supporter has at most one stamp per fixture. Organization passports group those stamps by match. Results, club identity, and venue remain visible in the client. Pre-v9 saves preserve their existing results and plans and gain passport stamps as new matchdays resolve.

The sector layouts and ground names are fictional pilot content. The editor works with Godot controls and block geometry. The banner workshop and the passports reuse the campaign calendar.

## Verification

The build passed with zero warnings and errors, and all 153 automated tests passed. The executable month, year, and season traces matched their original no-action baselines. Focused tests cover continuation through reload, carried-over versions, duplicate and unearned stamps, sector capacity, and layer bounds.

An independent headless Godot run saved a custom text design, confirmed it for the first home fixture, and added a shape in revision two. The original commitment kept revision one. The same banner was booked for the home and first away fixtures and had two recorded appearances and wear. Four home attendees and three away passengers earned stamps. Sofia had a home stamp and no away stamp. Save/reload preserved the result and retired banner exactly. The season, prior choreography and travel, Relationship Iceberg, candidacy and governance, and both regional split cases passed again.

Final visual assessment remains pending.

## Chants, atmosphere, and traditions

A confirmed home or away matchday plan also supports one paid rehearsal. North Bank pulse costs 20 units, needs one day, and starts at two voices. Two Ends echo costs 45 units, needs three days, and starts at four voices. On matchday the attendance roster determines whether the chant was silent, fragmented, or coordinated. The voices, home or away context, and match result contribute to the recorded crowd intensity.

Two coordinated performances of a chant establish an organization tradition. Its historical record keeps both performances visible in the archive. Later preparations need one fewer voice, and a performed tradition receives an atmosphere bonus. Phase 1 fixture scores and previous reservations remain the source of results and attendance.

Godot plays a short original synthesized rhythm after a performed chant and can replay it from the archive. Two rhythmic patterns and the recorded response drive the playback. The atmosphere mixer has independent volume and mute controls. Saves store the performance inputs and outcome, and the client renders audio on demand.

The solution passed 155 automated tests. The standalone month, year, and season traces still matched their original no-action outputs. A headless Godot run verified distinct PCM data for a home win and an away defeat, volume and mute, a fragmented second motif, a tradition, and exact reload. The editor, reusable banner, passports, matchday routes, and season passed again. Audio verification covered generated samples and playback state.

## Community events, collections, and player tier lists

The pilot offers a storytelling evening, food drive, and four-side supporter tournament. Local and open scales have different lead times, costs, and participant requirements. A club fixture blocks the same date. The organization pays at booking from ordinary cash or a community fund. The latter uses the existing restricted ledger. Matchday eligibility supplies the event roster. Cultural, community, or strategy skills change the result for the corresponding event. A short roster records an understaffed event and earns no collectible.

A completed event records its impact, awards a collectible with source and date, and adds a visit to the participating supporters' passports. Cultural and charity outcomes add local standing. Participation earns internal authority. Two completed storytelling events establish a tradition and increase the projected impact of later evenings. The tournament records a place among four sides using the participating team's effective strength.

Terrace achievement ratings use a completed event, a displayed banner, or scored choreography. Football season ratings use the result table. The client presents the evidence and simulation tier next to an organization's editable player tier. Player tiers persist separately by list and organization.

The playable Phase 3 scope in section 126 passed independent headless Godot validation. A campaign reserved all three event types, used both ordinary and restricted funding, resolved outcomes, and earned collectible and passport records. User tier selections remained independent of the model and survived reload. The editor, reusable banners, matchday passports, synthesized atmosphere, regional branch, leadership, relations, and season passed again. The build had zero warnings and errors and all 157 automated tests passed. No-action month, year, and season traces remained byte-identical.
