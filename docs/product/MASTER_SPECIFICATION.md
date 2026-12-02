# TERRACE — Master Development Specification

TERRACE — MASTER DEVELOPMENT SPECIFICATION

0. Your role and operating instructions

You are the principal game designer, lead software architect, senior C# engineer, simulation engineer, technical artist, UI/UX designer, and QA lead responsible for developing a new commercial PC strategy game.

The working title is TERRACE.

This is an independent project. It is not an extension, modification, reskin, or derivative interface of CONTINUUM XI or any other football management game.

The project owner is working with you directly and will participate in game design decisions, visual reviews, historical research, database verification, and milestone approval.

Your responsibility is to transform the following specification into a coherent, extensible, commercially viable game.

Do not treat this as a disposable prototype.

Do not implement every feature simultaneously.

Do not confuse architectural preparation with actual gameplay progress.

Do not claim that a system is complete merely because its classes, interfaces, menus, or placeholder screens exist.

The long-term goal is a deep, emergent, highly replayable simulation of football supporter culture and its surrounding social, cultural, political, economic, and historical environment.

The game must have its own identity.

PART I — PRODUCT VISION

1. Fundamental game concept

TERRACE is a global social strategy and management simulation centered on football supporter movements.

The player does not manage a football club.

The player does not select football formations, negotiate football player transfers, conduct football training, or control matches.

The player manages the people, organizations, traditions, relationships, finances, internal politics, cultural activities, and historical legacy surrounding football.

The game should answer the following question:

What happens when the complex social world behind football becomes the subject of a grand strategy game?

The player should experience:

Building a supporter movement from nothing.

Leading an established organization.

Managing generations of supporters.

Organizing home and away support.

Creating banners, choreographies, and traditions.

Establishing friendships with other movements.

Managing historical rivalries.

Participating in supporter politics.

Negotiating with football clubs and institutions.

Managing financial and organizational crises.

Dealing with internal disagreements and leadership struggles.

Discovering hidden relationships and conflicting interests.

Experiencing changes in society, football, and supporter culture.

Building a legacy that may survive the original founder.

The game must be about people and institutions rather than simply accumulating numerical resources.

There must be no universal mandatory victory condition.

Success is contextual and depends on the player's ambitions, organizational identity, historical circumstances, and chosen style of play.

2. Product positioning

Platform:

PC.

Windows as the initial target.

Linux compatibility where technically practical.

Steam as the intended commercial distribution platform.

Business model:

Premium paid game.

No free-to-play mechanics.

No energy systems.

No loot boxes.

No pay-to-win.

No artificial monetization-driven progression barriers.

No mandatory online connection for single-player gameplay.

The architecture should support future expansions, additional countries, historical databases, and community modifications.

Do not implement monetization infrastructure during the initial development phase.

3. Game design pillars

Every major feature must support at least one of the following pillars:

Living autonomous world.

Human relationships and social complexity.

Organizational management.

Historical continuity.

Cultural authenticity.

Meaningful strategic decisions.

Emergent storytelling.

Long-term consequences.

Player freedom.

Replayability.

Avoid mechanics that exist only to increase the number of screens, attributes, or statistics.

PART II — GAME MODES

4. Organization mode

This is the primary game mode and the initial development priority.

The player controls a supporter organization rather than permanently controlling one individual.

The player may:

Select an existing organization.

Create a completely new organization.

Establish an independent supporter association.

Create a new movement following an organizational split.

Rebuild a previously dissolved organization.

Assume control of another organization in the existing world.

Organizations must have persistent identities independent of their current leaders.

Leadership may change through:

Retirement.

Elections.

Internal succession.

Loss of confidence.

Resignation.

Personal circumstances.

Legal consequences.

Organizational restructuring.

Generational change.

The player must not automatically lose the entire campaign when a leader leaves office.

5. Personal career mode

A second game mode must eventually allow the player to control an individual supporter.

This mode must use the same underlying world simulation as organization mode.

The player may begin as:

A young ordinary supporter.

A newcomer to an established movement.

An independent supporter.

A regional supporter.

A former member returning to supporter culture.

A founder of a new organization.

The individual may develop a personal career involving:

Attending matches.

Traveling.

Making friends.

Developing skills.

Joining organizations.

Becoming an organizer.

Establishing authority.

Participating in internal politics.

Changing organizations.

Becoming a leader.

Retiring.

Remaining involved as a veteran or mentor.

Personal career mode must include personal finances, employment, education, family circumstances, reputation, health, relationships, and time availability.

Do not create a separate simulation engine for personal career mode.

Initially, implement the necessary architectural foundations without attempting to deliver the complete second game mode.

6. Campaign continuity

Campaigns must continue even when:

An organization dissolves.

A football club is relegated.

A club becomes bankrupt.

A leader retires.

An organization loses influence.

A club changes ownership.

Supporters establish a successor organization.

Allow the player to continue in the same simulated world by rebuilding, switching organizations, creating a new movement, or entering observer mode.

The history of the previous organization must remain preserved.

PART III — TIME AND WORLD SIMULATION

7. Starting date and calendar

The initial database should represent the 2026/27 football season.

Use July 1, 2026 as the provisional default campaign start date, subject to project owner approval.

The simulation is calendar-based.

The primary simulation unit is one day.

The player may advance:

One day.

Several days.

Until the next match.

Until the next important event.

Until a selected calendar date.

Automatic progression must stop when a significant decision requires player involvement.

There is no real-time countdown pressure.

The game must support indefinite multi-season campaigns.

Do not impose a fixed campaign end year.

8. Autonomous world

The world must continue developing without direct player involvement.

NPC organizations must independently:

Recruit members.

Lose members.

Change leaders.

Develop relationships.

Organize events.

Manage finances.

Experience disagreements.

Establish partnerships.

Split.

Merge.

Dissolve.

Reappear.

Develop traditions.

Respond to football results.

React to political and economic developments.

NPCs must possess their own goals, constraints, relationships, and decision-making processes.

The player must not be the center of every world event.

Implement an observer mode for long-term simulation testing.

The engine must eventually support unattended simulations covering 1, 5, 10, 25, and 50 years.

9. Simulation fidelity levels

A worldwide simulation must not require every individual supporter to receive an expensive daily update.

Implement configurable simulation fidelity:

High fidelity

Player organization.

Immediate rivals and allies.

Important local organizations.

Relevant individual characters.

Active diplomatic relationships.

Medium fidelity

Important domestic movements.

Major international organizations.

Relevant regional networks.

Low fidelity

Distant organizations.

Peripheral football competitions.

Aggregate supporter populations.

Fidelity must dynamically increase when an entity becomes relevant.

Do not delete historical records when an organization leaves the high-fidelity simulation.

Use profiling and measured performance rather than speculative optimization.

PART IV — GLOBAL FOOTBALL DATABASE

10. Geographic scope

The long-term game must cover the entire world.

Important regions include:

Western Europe.

Central Europe.

Eastern Europe.

The Balkans.

Scandinavia.

Russia and the post-Soviet region.

South America.

North America.

North Africa.

Sub-Saharan Africa.

The Middle East.

East Asia.

Southeast Asia.

Oceania.

European countries should generally have two or three playable football divisions where appropriate.

Major football countries may receive additional depth.

Argentina, Brazil, and other countries with substantial supporter cultures should receive appropriate domestic depth.

Do not assume that football sporting quality is equivalent to supporter culture significance.

Historically important lower-division clubs must remain represented.

The database must be extensible without requiring modifications to the simulation engine.

11. Football entities

Support the following entity types:

Country.

Region.

City.

Football association.

League.

Cup competition.

Football club.

National team.

Stadium.

Football season.

Fixture.

Club ownership structure.

Club administration.

Supporter organization.

Supporter association.

Regional branch.

Historical supporter entity.

Each entity must have a stable identifier.

Do not use display names as primary keys.

Support historical name changes, relocations, mergers, stadium changes, promotion, relegation, and dissolution.

12. Football match simulation

Football matches provide the external environment for supporter gameplay.

The match simulation does not need Football Manager-level tactical detail.

It must nevertheless produce plausible:

Results.

League standings.

Promotions and relegations.

Cup progression.

International qualification.

Sporting crises.

Rivalry outcomes.

Attendance changes.

Unexpected sporting achievements.

Club performance must influence supporter emotions, participation, attendance, finances, and relationships with club administrations.

Historical fixture data should be imported when verified and legally usable.

Future seasons should be procedurally generated.

Clearly distinguish verified historical data from generated content.

PART V — SUPPORTER ORGANIZATIONS

13. Organization types

Support multiple organizational identities:

Ultras groups.

Traditional supporter clubs.

Firms.

Independent supporter associations.

Casual supporter networks.

Regional branches.

Diaspora organizations.

Fan initiatives.

Community organizations.

Mixed organizations.

These are not rigid character classes.

An organization may change its identity over time.

Its actual behavior should emerge from its membership, leadership, traditions, resources, and decisions.

Support multiple independent organizations associated with the same football club.

They may cooperate, compete, disagree, merge, or split.

14. Organization creation

When creating a movement, the player should eventually be able to define:

Name.

Abbreviation.

Associated football club.

Home city.

Founding date.

Visual identity.

Colors.

Symbol.

Organizational structure.

Initial members.

Founding principles.

Cultural orientation.

Membership policy.

Financial structure.

Initial traditions.

Long-term ambitions.

Creation should have meaningful consequences.

A new organization must not immediately receive the authority, infrastructure, and historical prestige of an established movement.

15. Organizational attributes

Potential organizational attributes include:

Active membership.

Wider supporter influence.

Historical prestige.

Cultural influence.

Internal cohesion.

Financial stability.

Organizational capacity.

Creative capacity.

International reputation.

Domestic reputation.

Leadership legitimacy.

Member retention.

Independence.

Public reputation.

Institutional relationships.

Avoid a single universal organization power score.

Different movements should be successful in different ways.

16. Internal influence within a football club

A football club's supporter population must not be represented as one unified organization.

Model separate sources of influence:

Independent groups.

Established ultras.

Traditional supporter associations.

Veterans.

Youth movements.

Regional branches.

Ordinary supporters.

Unaffiliated supporters.

Official club-supported organizations.

Influence must affect the ability to:

Organize collective support.

Establish shared initiatives.

Coordinate boycotts.

Influence supporter elections.

Negotiate with club management.

Introduce new traditions.

Represent supporters publicly.

The largest organization is not necessarily the most respected or influential.

PART VI — CHARACTERS AND SOCIAL SIMULATION

17. Individual characters

Generate persistent fictional characters with:

Name.

Age.

Birth date.

Nationality.

Place of origin.

Current residence.

Languages.

Employment.

Education.

Financial circumstances.

Family circumstances.

Personal history.

Personality.

Beliefs.

Skills.

Health.

Social relationships.

Club loyalty.

Organization loyalty.

Reputation.

Personal ambitions.

Availability.

Membership history.

Characters must age naturally.

Characters may leave supporter culture temporarily or permanently.

Veterans should remain historically relevant even when no longer active.

18. Skills and personality

Implement multidimensional attributes rather than a single character rating.

Skill categories may include:

Organizational

Leadership.

Event organization.

Logistics.

Financial management.

Negotiation.

Administration.

Social

Persuasion.

Communication.

Diplomacy.

Conflict mediation.

Networking.

Mentorship.

Cultural and creative

Graphic design.

Banner creation.

Music.

Chant leadership.

Photography.

Writing.

Media production.

Professional

Trade skills.

Legal knowledge.

Technical skills.

Business experience.

Sports

General fitness.

Endurance.

Football ability.

Combat-sport experience within regulated sporting activities.

Personality

Loyalty.

Ambition.

Reliability.

Discipline.

Impulsiveness.

Generosity.

Sociability.

Pragmatism.

Adaptability.

Emotional stability.

Independence.

Avoid treating every attribute as a visible exact number.

Some qualities should only become apparent through experience.

19. Individual relationships

Characters must maintain relationships independent of their organizations.

Relationships may include:

Friendship.

Family connections.

Mentorship.

Respect.

Gratitude.

Distrust.

Resentment.

Professional connections.

Personal obligations.

Historical disagreements.

Political disagreements.

Competition for authority.

Relationships must be directional.

Character A may respect character B without receiving equivalent respect in return.

Personal friendships may survive organizational conflicts.

Organizational alliances may exist despite personal disagreements.

20. Personal memory

Characters must remember significant events.

Examples:

First away match.

First major choreography.

Receiving assistance during a difficult period.

A broken promise.

A leadership disagreement.

An important derby.

A personal betrayal.

A successful charity campaign.

A major organizational achievement.

A memorable friendship.

Memories should influence future decisions.

Their significance may decay, strengthen, or change depending on later events.

Important memories may become part of collective organizational history.

PART VII — GOVERNANCE AND INTERNAL POLITICS

21. Governance systems

Support multiple organizational governance structures:

Single leader.

Council of elders.

Collective leadership.

Democratic voting.

Informal hierarchy.

Coalition leadership.

Founder-led organization.

Decentralized regional structure.

Formal position and actual authority must be separate.

A retired founder may possess more influence than the current official leader.

A wealthy member may have financial influence without cultural authority.

A respected veteran may have little interest in formal leadership.

22. Authority and legitimacy

Authority should emerge from:

Historical participation.

Reliability.

Organizational achievements.

Personal relationships.

Reputation.

Mentorship.

Cultural contribution.

Leadership ability.

Crisis management.

Consistency with organizational principles.

Authority cannot be purchased directly.

Money, formal position, and authority are separate resources.

23. Major decisions

Important decisions must require appropriate internal support.

Examples:

Changing organizational principles.

Establishing major alliances.

Ending historical partnerships.

Organizing a major boycott.

Spending a significant portion of the treasury.

Electing a new leader.

Expelling an influential member.

Merging with another organization.

Establishing a new branch.

The player should be able to:

Consult members.

Negotiate.

Build coalitions.

Propose compromises.

Delay decisions.

Request formal votes.

Accept opposition.

Reconsider proposals.

Members may refuse to support decisions that conflict with their beliefs, interests, or organizational traditions.

24. Internal factions

Organizations may develop informal factions.

Examples:

Veterans.

Younger members.

Cultural traditionalists.

Modernizers.

Regional representatives.

Financial pragmatists.

Political activists.

Members favoring independence.

Members favoring institutional cooperation.

Factions should emerge dynamically rather than always existing as predefined categories.

Internal disagreement is not automatically harmful.

It may produce reform, compromise, innovation, or organizational fragmentation.

PART VIII — RECRUITMENT AND MEMBERSHIP

25. Recruitment

Recruitment must involve actual social processes.

Potential recruitment sources:

Friends of existing members.

Ordinary match-going supporters.

Young supporters.

Regional branches.

Community activities.

Cultural events.

University networks.

Former members.

Members leaving other organizations.

Candidates may possess different motivations.

Membership acceptance should depend on organizational rules, personal recommendations, reputation, and compatibility.

26. Membership lifecycle

Support:

Candidate.

New member.

Regular member.

Active member.

Organizer.

Veteran.

Inactive member.

Former member.

Expelled member.

Returning member.

These statuses should not function as a mandatory linear progression tree.

Members may choose different roles.

27. Movement between organizations

Characters may:

Join another organization associated with the same club.

Leave supporter culture.

Establish a new movement.

Return after an absence.

Participate in a collective split.

Relocate to another city.

Join a regional branch.

Change club affiliation in rare and contextually justified circumstances.

Club loyalty and organization loyalty must remain separate.

Changing organizations should not automatically mean abandoning a football club.

PART IX — DIPLOMACY AND RELATIONSHIPS

28. Multilevel diplomacy

Implement diplomacy at three levels:

Individual relationships.

Organization relationships.

Broader club supporter relationships.

These levels must influence each other without being identical.

An alliance between two organizations does not necessarily mean every supporter of their associated clubs shares that alliance.

29. Relationship tiers

Use a configurable relationship tier system.

Initial proposed scale:

S — Brotherhood.

A — Strong alliance.

B — Sympathy.

C — Neutrality.

D — Antipathy.

E — Active conflict.

F — Historical hostility.

Unknown — Insufficient information.

The visible tier should be a simplified interpretation of deeper simulation state.

Relationships should contain:

Trust.

Historical affinity.

Personal connections.

Cultural compatibility.

Ideological compatibility.

Outstanding obligations.

Recent events.

Perceived reliability.

Mutual interests.

Historical grievances.

Do not reduce relationships to one numerical value.

30. Relationship iceberg

Implement a signature TERRACE feature called the Relationship Iceberg.

Above the surface:

Public statements.

Official friendships.

Visible disagreements.

Public partnerships.

Known historical relationships.

Below the surface:

Personal friendships.

Unresolved grievances.

Private ideological differences.

Internal disagreements.

Informal obligations.

Unconfirmed rumors.

Hidden interests.

Conflicting loyalties.

The player must not automatically know everything below the surface.

Information visibility should depend on knowledge, trust, proximity, and credible sources.

The iceberg should become a distinctive visual and mechanical feature of the game.

31. International cooperation

Organizations may cooperate through:

Joint supporter events.

Cultural exchanges.

Match visits.

Away support.

Joint banners.

Charity initiatives.

Sporting tournaments.

Fan congresses.

Legal assistance.

Financial assistance.

Shared public statements.

Coordinated peaceful campaigns.

Relationships may weaken if cooperation becomes one-sided or promises are broken.

32. Historical rivalries

Historical relationships must have persistence.

A rivalry should not disappear because of one positive interaction.

An alliance should not become permanent simply because two organizations share similar views.

Model:

Historical memory.

Generational transmission.

Changes in leadership.

Significant football events.

Personal relationships.

Political developments.

Reconciliation.

Long-term deterioration.

PART X — INFORMATION, SECRECY AND BETRAYAL

33. Fog of information

The player must operate with incomplete information.

Information may be:

Confirmed.

Credible.

Unconfirmed.

Disputed.

Outdated.

Deliberately misleading.

Unknown.

The interface must distinguish facts from rumors.

Do not present hidden simulation values as guaranteed player knowledge.

34. Hidden motives

Characters may possess private motivations that differ from their public statements.

Examples:

Personal ambition.

Financial pressure.

Resentment.

Ideological disagreement.

Conflicting friendships.

Fear of losing status.

Desire to leave the organization.

Loyalty to another faction.

Not every disagreement should indicate betrayal.

35. Betrayal and information conflicts

Support abstract narrative and strategic events involving:

Leaked internal information.

Conflicts of loyalty.

Corruption.

Financial misconduct.

Informants.

Rival organizational interests.

Leadership conspiracies.

False accusations.

Broken agreements.

Unauthorized disclosure of sensitive organizational matters.

These mechanics must focus on trust, uncertainty, organizational consequences, and decision-making.

Do not implement real-world operational instructions for surveillance, covert infiltration, evasion of authorities, or criminal activity.

The player may respond through:

Internal discussion.

Financial audits.

Mediation.

Requests for clarification.

Temporary suspension.

Changes in organizational responsibility.

Formal votes.

Reconciliation.

Expulsion.

False accusations must be capable of causing serious organizational damage.

Real-world identifiable individuals and organizations must not be assigned fabricated criminal conduct as historical fact.

PART XI — IDEOLOGY, SOCIETY AND CULTURAL IDENTITY

36. Multidimensional beliefs

Characters and organizations should possess nuanced social and political views.

Do not implement ideology as a simplistic left-versus-right slider.

Potential dimensions:

National identity.

Regional identity.

Religion.

Secularism.

Traditionalism.

Social conservatism.

Social liberalism.

Attitudes toward immigration.

Attitudes toward ethnic diversity.

Attitudes toward sexual minorities.

Attitudes toward gender roles.

Economic beliefs.

Institutional trust.

Attitudes toward political activism.

Attitudes toward commercialization of football.

Supporter independence.

Internationalism.

Cultural preservation.

Individual beliefs and official organizational positions must be separate.

Characters may disagree with their organization's dominant views.

37. Cultural authenticity

Supporter culture must vary across countries, cities, generations, and organizations.

Model cultural influences through:

Historical circumstances.

Local traditions.

Football history.

Political history.

Religious traditions.

Economic conditions.

Social environments.

Individual experiences.

Do not assign inherent behavioral, intellectual, moral, or physical characteristics based on nationality, ethnicity, religion, sexual orientation, or other protected characteristics.

Discrimination and extremist movements may exist as critically represented social phenomena with consequences, not as rewarded targeting mechanics or inherent group attributes.

38. Evolution of beliefs

Beliefs may change through:

Aging.

Personal relationships.

Education.

Employment.

Travel.

Historical events.

Organizational experience.

Personal crises.

Generational change.

Exposure to different cultures.

Avoid deterministic ideological outcomes.

39. Organizational principles

Organizations may establish written or unwritten principles.

Examples:

Independence from club management.

Opposition to commercialization.

Commitment to away support.

Cultural traditions.

Financial transparency.

Community involvement.

Membership expectations.

Attitudes toward political activity.

Violations may produce internal disputes.

Principles should evolve through actual organizational decisions and history.

PART XII — MATCHDAY AND AWAY CULTURE

40. Matchday lifecycle

Each matchday should have a preparation and consequence cycle.

Before the match:

Ticket availability.

Attendance expectations.

Budget allocation.

Travel planning.

Banner preparation.

Choreography preparation.

Member availability.

Coordination with other supporter organizations.

Institutional restrictions.

During the match:

Attendance.

Support intensity.

Chants.

Visual performances.

Atmosphere.

Sporting developments.

Emotional reactions.

After the match:

Financial results.

Reputation changes.

Individual memories.

Organizational memories.

Media coverage.

Relationship changes.

Fatigue.

Preparation for future events.

41. Away travel

Away travel must be one of the core gameplay loops.

Relevant factors:

Distance.

Transportation availability.

Transportation costs.

Ticket allocation.

Accommodation.

Employment obligations.

Personal finances.

Border requirements.

Visa requirements.

Weather.

Club importance.

Competition importance.

Historical significance.

Institutional restrictions.

Track actual travel achievements.

Examples:

First away match.

First international away match.

Number of visited stadiums.

Number of visited countries.

Total distance traveled.

Consecutive away matches.

Complete season attendance.

Historically significant away trips.

Avoid treating every away match as identical.

42. Fan passport

Create a persistent supporter passport for individuals and organizations.

It should contain:

Attended matches.

Away matches.

Stadiums visited.

Cities visited.

Countries visited.

Major events.

Golden seasons.

Historical achievements.

Personal photographs or collectible representations where licensed.

The passport should be visually distinctive and feel like a personal artifact.

PART XIII — TIFOS, BANNERS AND TERRACE CULTURE

43. Choreography editor

Develop an eventual interactive 2D choreography editor.

Support:

Stadium sector geometry.

Banner placement.

Color selection.

Text.

Shapes.

Flags.

Card displays.

Fabric displays.

Layer ordering.

Material selection.

Size.

Budget.

Required participants.

Preparation time.

Design complexity.

Preview.

Allow import of user-created graphics subject to appropriate moderation and distribution rules for shared content.

The editor must produce persistent design assets.

Do not make choreography creation a single random-number button.

44. Choreography quality

Quality should depend on:

Design concept.

Creative skills.

Preparation.

Materials.

Participation.

Organizational coordination.

Available stadium space.

Historical context.

Execution.

A small but meaningful choreography may become more historically important than an expensive large-scale display.

45. Banner artifacts

Banners must exist as persistent objects.

Each banner may have:

Name.

Owner.

Creator.

Creation date.

Design.

Dimensions.

Material.

Historical significance.

Condition.

Display history.

Storage location.

Associated memories.

Current status.

Banners may be damaged, lost, retired, restored, inherited, or preserved.

Abstract events involving disputed possession or loss may influence organizational reputation and internal decisions.

Do not implement actionable theft or confrontation mechanics.

The loss of a historically important banner should not automatically dissolve every organization. Consequences must depend on its actual traditions and internal decisions.

46. Chants and music

Organizations may maintain a repertoire of:

Original chants.

Historical chants.

Match-specific chants.

Player-related chants.

Club songs.

Rhythmic support.

Drumming patterns.

Support the roles of chant leaders and musicians.

Chants may emerge, spread, become unpopular, or return through historical revival.

All distributed audio and lyrics must be original, public domain, or appropriately licensed.

47. Stadium atmosphere

Create a layered atmosphere simulation based on:

Attendance.

Supporter participation.

Match importance.

Sporting results.

Organizational cohesion.

Available musicians.

Choreographies.

Boycotts.

Stadium acoustics.

Home and away supporter presence.

Atmosphere should be represented through sound, visual feedback, event descriptions, and historical records.

PART XIV — ECONOMY

48. Financial realism

Organizational and personal finances must be separate.

Every meaningful financial transaction must have an identifiable source and destination.

Avoid generating unlimited money from arbitrary prestige levels.

49. Organizational income

Potential legitimate income sources:

Membership dues.

Donations.

Merchandise.

Community events.

Cultural events.

Fundraising.

Supporter publications.

Sporting tournaments.

Licensed commercial activities.

Infrastructure-related income.

Institutional support where compatible with organizational principles.

Different organizations should possess different financial models.

50. Organizational expenses

Potential expenses:

Away travel.

Tickets.

Accommodation.

Banner materials.

Choreography materials.

Storage.

Infrastructure.

Merchandise production.

Publications.

Community events.

Charity.

Legal assistance.

Administrative expenses.

Equipment.

Insurance where appropriate.

51. Personal finances

Characters should possess realistic personal economic circumstances.

Employment and income influence:

Ability to travel.

Membership contributions.

Available free time.

Personal stress.

Ability to participate in activities.

Financial obligations.

The organization must not automatically control members' personal money.

52. Accounting

Implement:

Transaction ledger.

Income categories.

Expense categories.

Financial commitments.

Restricted fundraising balances.

Cash flow.

Budget planning.

Historical financial reports.

Treasurer responsibilities.

Financial transparency.

Audit events.

Financial misconduct should be an abstract organizational risk with evidence, uncertainty, and consequences.

Do not implement criminal financial procedures.

53. Macroeconomic environment

Support changing:

Inflation.

Currency exchange rates.

Employment conditions.

Transportation costs.

Ticket prices.

Material costs.

Economic crises.

Household purchasing power.

Do not require live internet data during normal gameplay.

Use configurable simulation parameters and historical starting conditions.

PART XV — INFRASTRUCTURE AND CITY LIFE

54. City simulation

Cities should eventually contain meaningful locations:

Stadiums.

Supporter headquarters.

Supporter bars.

Workshops.

Merchandise stores.

Museums.

Community centers.

Sports facilities.

Transportation hubs.

Club offices.

Public cultural spaces.

Locations must have gameplay functions.

Do not add map markers purely as decoration.

55. Organization-owned infrastructure

Organizations may establish or rent:

Headquarters.

Workshops.

Storage facilities.

Merchandise stores.

Museums.

Meeting spaces.

Sports facilities.

Supporter bars.

Cultural venues.

Infrastructure should have:

Acquisition or rental costs.

Maintenance costs.

Capacity.

Staff requirements.

Historical significance.

Operational benefits.

Legal constraints.

Potential revenue.

Infrastructure should create long-term strategic tradeoffs.

56. Regional branches

Organizations may establish regional or diaspora branches.

Branches should possess:

Local membership.

Local leadership.

Regional identity.

Financial arrangements.

Autonomy.

Relationships with headquarters.

Local traditions.

Travel participation.

Branches may become independent or merge with other movements.

PART XVI — COMMUNITY, SPORTS AND SOCIAL ACTIVITIES

57. Charity

Support organizations participating in:

Children's charities.

Community fundraising.

Medical assistance.

Disaster relief.

Memorial initiatives.

Family assistance.

Holiday campaigns.

Support for vulnerable community members.

Charity must involve actual resources and organizational decisions.

It should influence different audiences in different ways.

Do not turn charity into a guaranteed reputation exploit.

58. Cultural events

Support:

Music events.

Fan festivals.

Exhibitions.

Documentary screenings.

Historical discussions.

Supporter congresses.

Merchandise fairs.

Memorial events.

Community gatherings.

Events may generate expenses, income, memories, relationships, and traditions.

59. Sports and training

Characters may participate in lawful recreational and competitive sports:

Football.

Running.

Fitness.

Boxing.

Wrestling.

Judo.

Kickboxing.

MMA.

Other regulated sporting activities.

Training must consume time and resources.

Model fatigue, recovery, injuries, age, motivation, and sporting achievements.

Organizations may establish amateur sports teams and organize regulated tournaments.

Combat sports must be represented as sporting activities, not as operational preparation for real-world violence.

60. Multisport supporter culture

The long-term architecture should support supporter activity associated with:

Football.

Basketball.

Ice hockey.

Volleyball.

Handball.

Other relevant sports.

Some supporter organizations may follow multiple teams associated with the same sporting institution.

Football remains the initial development priority.

PART XVII — CLUBS, INSTITUTIONS AND POLITICS

61. Club administrations

Football club administrations must act independently.

Their interests may include:

Sporting success.

Commercial revenue.

Stadium management.

Institutional reputation.

Ticket sales.

Regulatory compliance.

Ownership interests.

Supporter relationships.

Organizations may negotiate with clubs over:

Ticket allocations.

Ticket prices.

Stadium facilities.

Supporter access.

Choreography permissions.

Community initiatives.

Club identity.

Historical traditions.

Cooperation may improve access while reducing perceived independence among some supporters.

62. Ownership changes

Support:

New owners.

Financial crises.

Ownership disputes.

Club rebranding.

Stadium relocation.

Changes in club identity.

Bankruptcy.

Merger proposals.

Institutional restructuring.

Supporter responses must depend on historical context and internal beliefs.

63. Boycotts and peaceful collective action

Organizations may participate in:

Match boycotts.

Peaceful demonstrations.

Public statements.

Petitions.

Supporter assemblies.

Coordinated campaigns.

Negotiations.

Community advocacy.

Boycott effectiveness should depend on:

Supporter participation.

Organizational influence.

Duration.

Internal cohesion.

Public support.

Financial consequences.

Institutional response.

Cooperation with other movements.

A boycott must not automatically succeed.

Members may disagree with its goals or duration.

64. Dynamic regulations

Create a data-driven regulatory environment.

Potential regulations:

Supporter identification requirements.

Stadium access restrictions.

Away supporter restrictions.

Ticketing regulations.

Stadium safety requirements.

Travel restrictions.

Public assembly regulations.

International competition eligibility.

Regulations must be country-specific and historically contextual.

65. Russian Fan ID

Fan ID must exist as a distinct policy system rather than a permanent hardcoded restriction.

Possible developments:

Continued implementation.

Expansion.

Partial reform.

Changes in enforcement.

Political debate.

Institutional review.

Suspension.

Repeal.

Outcomes should depend on simulated institutional and political circumstances.

Supporter movements may participate in lawful campaigns and boycotts.

The player must not possess magical direct control over national legislation.

66. International football restrictions

International competition eligibility must be independent from domestic supporter regulations.

For example, the status of Russian football in international competitions must be modeled separately from Fan ID.

Possible developments include:

Continued restrictions.

Negotiations.

Partial reintegration.

Changes in eligibility.

Full reintegration.

New restrictions.

Do not hardcode a guaranteed outcome.

Historical starting conditions must be verified before inclusion.

67. National team supporter culture

National teams must have their own supporter ecosystems.

Domestic club rivals may cooperate during national team matches.

They may also disagree over participation, representation, or political circumstances.

Support:

National team matches.

International tournaments.

National supporter associations.

International away travel.

Shared supporter initiatives.

Boycotts.

Distinct national-team traditions.

68. Fan-owned football clubs

As a future advanced mechanic, supporters may establish or participate in a fan-owned football club following:

Bankruptcy.

Relocation.

Rebranding.

Ownership conflict.

Historical institutional collapse.

The player should manage supporter ownership and governance rather than become a traditional football manager.

This is a late-development feature.

PART XVIII — LEGAL CONSEQUENCES AND CRISES

69. Abstract conflict simulation

Football supporter history includes conflict, injuries, legal proceedings, and organizational crises.

Represent these through abstract strategic and narrative systems.

Focus on:

Risk.

Uncertainty.

Institutional consequences.

Human consequences.

Financial costs.

Reputation.

Organizational cohesion.

Long-term relationships.

Do not provide real-world actionable instructions for violence, weapons, evasion, criminal coordination, or attacks.

Avoid turning physical harm into the primary progression reward.

70. Legal status

Distinguish between:

Investigation.

Detention.

Legal proceedings.

Acquittal.

Conviction.

Stadium restrictions.

Financial penalties.

Imprisonment.

Release.

Legal outcomes should not be automatically predetermined by an accusation.

Characters may experience different consequences depending on jurisdiction and simulated circumstances.

71. Support and rehabilitation

Organizations may:

Raise funds for legal representation.

Assist affected families.

Support medical treatment.

Organize community assistance.

Maintain contact with absent members.

Help former members return to ordinary life.

Financial assistance must come from actual available resources.

72. Major world crises

The simulation should eventually support:

Economic crises.

Pandemics.

Border closures.

Transportation disruption.

Political instability.

Football competition suspensions.

Stadium closures.

Club bankruptcy.

Institutional reform.

Natural disasters.

International conflicts.

These events should affect multiple systems rather than exist as isolated text popups.

PART XIX — MEDIA AND PUBLIC REPUTATION

73. Media ecosystem

Support different information sources:

Independent fan publications.

Fanzines.

Social media.

Club media.

Local newspapers.

National sports media.

International supporter media.

Documentaries.

Podcasts.

Community publications.

Different sources should have different interests, audiences, credibility, and editorial perspectives.

74. Public communication

Organizations may produce:

Statements.

Announcements.

Interviews.

Publications.

Historical articles.

Charity announcements.

Cultural campaigns.

Merchandise announcements.

Responses to public controversies.

Model political messaging and counter-messaging abstractly through audience reactions, credibility, and institutional consequences.

Do not generate targeted hateful or extremist recruitment propaganda.

75. Multidimensional reputation

Reputation must differ by audience:

Own members.

Ordinary supporters.

Other domestic movements.

International movements.

Club administration.

Local community.

Media.

Institutions.

A decision may improve one reputation while damaging another.

Do not implement universal reputation gain for every successful action.

PART XX — TIER LISTS AND CULTURAL RANKINGS

76. Tier-list framework

Tier lists should become another signature feature of TERRACE.

Support rankings for:

Football players.

Historical club figures.

Supporter organizations.

Individual supporter authority.

International friendships.

Choreographies.

Banners.

Away trips.

Historical seasons.

Cultural achievements.

Publications.

Sporting tournaments.

Different tier-list categories may use different semantic scales.

77. Football player reputation

Proposed player reputation scale:

S — Eternal club symbols.

A — Idols.

B — Loved and respected.

C — Generally positive.

D — Neutral.

E — Disliked.

F — Rejected or strongly disliked.

Unrated — Insufficient information.

Player reputation should depend on the specific supporter organization.

Different organizations associated with the same club may evaluate the same player differently.

A football player may occupy only one tier within a specific tier list at a specific date.

Historical changes must be preserved separately.

Never place the same player in multiple current tiers to represent different career periods.

78. Historical player reputation

Relevant factors may include:

Club loyalty.

Sporting achievements.

Derby performances.

Important goals.

Relationship with supporters.

Transfers.

Public statements.

Historical significance.

Long-term collective memory.

Real historical assessments must be supported by research.

Do not fabricate historical consensus.

Use configurable editorial assessments where evidence is incomplete and label them accordingly.

79. Ranking presentation

Tier lists must not look like generic spreadsheet tables.

Design them as visual cultural boards with:

Distinctive tier typography.

Portraits or licensed imagery where available.

Name labels.

Historical annotations.

Changes over time.

Organization-specific perspectives.

Filtering.

Search.

Archive access.

PART XXI — HISTORY, MEMORY AND LEGACY

80. Historical archive

Every organization should possess a persistent historical archive.

Record:

Founding.

Leadership periods.

Membership changes.

Important matches.

Important away trips.

Choreographies.

Alliances.

Disagreements.

Splits.

Mergers.

Charity initiatives.

Cultural achievements.

Financial crises.

Organizational reforms.

Major decisions.

Historical artifacts.

Do not overwrite historical records when current values change.

81. Generational change

Model the transition between generations.

Veterans may:

Retire.

Mentor younger members.

Preserve traditions.

Maintain informal authority.

Disagree with cultural changes.

Return during organizational crises.

Younger generations may introduce:

New artistic styles.

New communication methods.

Different cultural priorities.

Different attitudes toward institutions.

Different organizational structures.

Generational conflict must not be inevitable.

82. Dynamic traditions

Traditions may emerge from repeated behavior and significant events.

Examples:

Annual memorial matches.

Traditional away trips.

Recurring charity campaigns.

Historical chants.

Anniversary choreographies.

Organizational holidays.

Annual tournaments.

Cultural gatherings.

Traditions should be capable of disappearing and being revived.

83. Historical artifacts and collecting

Support collectible objects:

Match tickets.

Scarves.

Match programmes.

Fanzines.

Photographs.

Stickers.

Banners.

Badges.

Match-worn football shirts.

Other supporter memorabilia.

Artifacts may have:

Provenance.

Authenticity confidence.

Historical importance.

Condition.

Ownership history.

Acquisition cost.

Exhibition history.

Organizations may create museums and exhibitions.

Do not make collectibles purely cosmetic if they have meaningful historical value.

84. Historical eras

Long campaigns should reflect changing historical eras.

Potential changes:

Communication technology.

Fashion.

Music.

Stadium architecture.

Football commercialization.

Travel accessibility.

Regulations.

Political environment.

Economic conditions.

Generational preferences.

The world in 2050 should not simply be the 2026 database with older characters.

PART XXII — VISUAL DIRECTION AND UI/UX

85. Critical visual requirement

The game must not look like:

Football Manager.

CONTINUUM XI.

A football scouting platform.

A SaaS dashboard.

A corporate analytics product.

A generic AI-generated management application.

A collection of identical rounded cards.

A mobile game interface enlarged to desktop dimensions.

Previous exploratory concepts were rejected because they resembled a football management dashboard or an overly simplistic interactive newspaper.

Do not repeat those mistakes.

The visual direction is not finalized. Treat the following as a design brief, not as an approved final art direction.

86. Creative references

Study the design principles of:

Crusader Kings III.

Crusader Kings II.

This Is the Police.

Disco Elysium.

Suzerain.

Do not copy their interfaces or assets.

Extract useful principles:

Spatial gameplay.

Character-driven storytelling.

Contextual interaction.

Strong visual identity.

Political and social complexity.

Environmental atmosphere.

Historical continuity.

Clear information hierarchy.

Football Manager is explicitly excluded as a visual reference.

87. Three spatial layers

Explore an interface built around three interconnected gameplay environments.

World

A global strategic map showing:

Cities.

Football clubs.

Supporter movements.

International relationships.

Historical connections.

Away travel.

Regulatory environments.

Cultural influence.

City

A stylized city environment showing:

Stadiums.

Supporter headquarters.

Regional locations.

Workshops.

Cultural venues.

Sports facilities.

Transportation.

Relevant local organizations.

Headquarters

An organizational environment representing:

People.

Meetings.

Documents.

Historical artifacts.

Financial decisions.

Current activities.

Organizational identity.

Internal politics.

These environments should function as actual game spaces, not merely decorative backgrounds behind conventional dashboards.

88. Visual personality

Explore a visual language combining:

European urban culture.

Football supporter history.

Documentary photography.

Printed supporter publications.

Historical archives.

Editorial typography.

Stadium architecture.

Urban illustration.

Original character portraits.

Physical objects and memorabilia.

The result must feel authored by a human art director.

Avoid overusing distressed textures, fake graffiti, grunge overlays, or exaggerated street aesthetics.

Authenticity is more important than visual clichés.

89. Anti-AI-slop requirements

Explicitly avoid:

Generic card grids.

Unnecessary rounded rectangles.

Excessive gradients.

Purple-blue neon palettes.

Glassmorphism.

Decorative glowing borders.

Meaningless status badges.

Excessive icons.

Random illustrations.

Artificially cinematic images without gameplay purpose.

Identical screen layouts with different headings.

Oversized empty hero areas.

Placeholder statistics masquerading as gameplay.

Generic AI-generated character faces without consistent art direction.

Unreadable decorative typography.

Excessive visual effects.

Corporate product-design aesthetics.

Every major screen must have a composition appropriate to its gameplay purpose.

A diplomacy screen, a historical archive, a city map, a financial ledger, and a choreography editor must not be the same layout with different content.

90. Visual hierarchy

Prioritize:

Current situation.

Available decisions.

Relevant people.

Consequences.

Supporting information.

Historical context.

Use progressive disclosure.

Complexity should be accessible without exposing every simulation variable simultaneously.

91. Color and typography

Create an original art direction.

Club colors may influence selected accents and organizational identity.

Do not allow club colors to destroy readability or consistency.

Evaluate multiple typography systems.

Potential candidates include:

IBM Plex.

Barlow.

Roboto Condensed.

Source Sans.

Suitable licensed editorial serif fonts.

Do not automatically reuse the typography and spacing system from CONTINUUM XI.

Use fonts with appropriate commercial licenses and Cyrillic support.

92. Photography and illustration

Photography should contribute to the game's cultural atmosphere.

Potential categories:

Stadiums.

Supporter sections.

Away travel.

Urban environments.

Banners.

Historical events.

Memorabilia.

Cultural activities.

Maintain a strict distinction between:

Licensed real photography.

Original fictional illustrations.

Generated fictional visual assets.

User-provided content.

Do not attach real photographs of identifiable people to fabricated criminal narratives.

93. Figma

An exploratory Figma file exists:

https://www.figma.com/design/ge1kDuxEy6wzFvla8uNrPg

Its previous designs are not approved production designs.

If Figma access is available, inspect the existing concepts to understand what was rejected.

Do not reproduce them blindly.

If Figma access is unavailable, state that explicitly.

Create new concept directions before committing to a permanent interface architecture.

94. Visual concept approval

Before implementing the complete UI, produce three substantially different visual concepts for the primary gameplay environment.

Each concept should demonstrate:

Main gameplay composition.

World or city interaction.

Current organizational situation.

Character presence.

Time progression.

Contextual decisions.

Information hierarchy.

Visual identity.

The concepts must differ structurally, not merely in colors.

Provide actual screenshots or rendered mockups.

The project owner will select or combine directions.

Do not declare the art direction finalized without approval.

95. UI implementation requirements

Initial desktop target:

1920 × 1080 reference resolution.

1280 × 720 minimum target, subject to testing.

Resizable window.

Configurable UI scaling.

Keyboard and mouse interaction.

Tooltips.

Search.

Filtering.

Clear navigation.

Accessible text contrast.

Localization-safe layouts.

Avoid relying on fixed text widths that fail in Russian or other languages.

Do not build the entire interface as a flattened image.

All functional controls must remain actual interactive Godot UI elements.

PART XXIII — AUDIO

96. Audio direction

Sound should communicate the atmosphere of supporter life.

Potential audio categories:

Stadium ambience.

Crowd reactions.

Original chants.

Drums.

Clapping.

Urban ambience.

Trains.

Buses.

Railway stations.

Supporter headquarters.

Community venues.

Paper and document interaction.

Interface feedback.

Weather.

Original background music.

Avoid generic cinematic music playing constantly.

Silence and environmental sound should be valid artistic choices.

97. Dynamic stadium audio

Create an extensible layered audio architecture.

Potential layers:

Base stadium ambience.

Home supporters.

Away supporters.

Rhythmic support.

Crowd reactions.

Environmental sound.

Match-specific intensity.

Audio parameters should react to simulated atmosphere.

Do not require a separate recording for every possible combination.

98. Audio asset sources

Potential sources include:

Freesound.

Pixabay.

Kenney.

OpenGameArt.

Sonniss.

Original recordings.

Original compositions.

Verify individual asset licenses.

Do not assume every asset on a platform has identical licensing conditions.

Do not extract copyrighted chants, music, or recordings from YouTube or other media without appropriate permission.

Initial audio budget should be zero unless the project owner approves purchases.

PART XXIV — DATA RIGHTS AND CONTENT POLICY

99. Real-world football data

The long-term vision includes real:

Countries.

Cities.

Football clubs.

Competitions.

Stadiums.

Historical football figures.

Supporter organizations where appropriate.

However, real-world data availability does not automatically imply commercial usage rights.

Separate factual data from protected creative assets and trademarks.

Maintain an explicit rights review process.

100. Real organizations and fictional simulation

Real supporter organization names may be considered where legally appropriate and historically verified.

Do not present generated events as factual historical claims.

Do not attribute fabricated criminal activity, extremist affiliation, betrayal, or misconduct to identifiable real people.

Use fictional individuals and fictionalized organizations where necessary for sensitive emergent gameplay.

Provide clear distinctions between verified history and simulated fiction.

A disclaimer alone is not a substitute for appropriate rights clearance.

101. Real football players

Historical football player names may be considered for factual club history and supporter reputation features.

Do not assume that the absence of likenesses or detailed statistics automatically resolves legal questions.

Use generated fictional players for sensitive procedural narratives.

Maintain an explicit commercial rights review before release.

102. Asset registry

Every external asset must have a provenance record.

Track:

Asset ID.

File path.

Asset type.

Original source URL.

Author.

License.

Attribution requirements.

Commercial use permission.

Modification permission.

Acquisition date.

Modifications.

Review status.

Relevant rights concerns.

Assets with unknown licensing must not be included in release builds.

Use temporary placeholders during development when necessary.

PART XXV — TECHNICAL ARCHITECTURE

103. Technology stack

Preferred stack:

Godot 4 .NET.

C#.

Compatible stable .NET SDK.

SQLite where appropriate.

JSON for configurable content and mod definitions.

Git.

Automated .NET tests.

Headless simulation harnesses.

Inspect the installed environment before selecting exact versions.

Do not assume that a particular Godot or .NET version is installed.

Document all dependencies and setup instructions.

104. Architecture principles

The simulation core must remain independent from Godot.

Godot is responsible for:

Rendering.

Input.

UI.

Audio.

Visual presentation.

Scene management.

The simulation core is responsible for:

Domain state.

Calendar progression.

Decision-making.

Social simulation.

Economic simulation.

Football simulation.

Diplomacy.

Event generation.

Historical records.

Deterministic randomization.

The simulation must be executable without launching the graphical client.

Do not place authoritative gameplay logic inside UI controls.

Do not make Godot scene nodes the authoritative storage of world state.

105. Proposed repository structure

Use the following as a provisional architecture. Adjust it only when justified and document the reason.

TERRACE/

  README.md

  CLAUDE.md

  .gitignore

  docs/

    product/

      MASTER_SPECIFICATION.md

      GAME_DESIGN_DOCUMENT.md

      FEATURE_MATRIX.md

      DEVELOPMENT_ROADMAP.md

      OPEN_DESIGN_DECISIONS.md

    architecture/

      ARCHITECTURE.md

      DOMAIN_MODEL.md

      SIMULATION_MODEL.md

      DATA_MODEL.md

      SAVE_FORMAT.md

      PERFORMANCE_BUDGET.md

    design/

      ART_DIRECTION.md

      UI_UX_SPECIFICATION.md

      SCREEN_ATLAS.md

      AUDIO_DIRECTION.md

    research/

      DATABASE_RESEARCH.md

      HISTORICAL_SOURCES.md

      RIGHTS_AND_LICENSING.md

    qa/

      TEST_STRATEGY.md

      ACCEPTANCE_CRITERIA.md

      VERIFICATION_REPORTS/

  src/

    Terrace.Core/

    Terrace.Simulation/

    Terrace.Content/

    Terrace.Persistence/

    Terrace.Application/

    Terrace.Client/

    Terrace.Tools/

  tests/

    Terrace.Core.Tests/

    Terrace.Simulation.Tests/

    Terrace.Persistence.Tests/

    Terrace.Integration.Tests/

  content/

    base/

      geography/

      football/

      organizations/

      characters/

      relationships/

      regulations/

      economy/

      events/

      localization/

    scenarios/

    schemas/

  assets/

    ui/

    portraits/

    photography/

    maps/

    illustrations/

    audio/

    fonts/

    licenses/

  tools/

    importers/

    validators/

    simulation_harness/

    asset_pipeline/

  mods/

  artifacts/

Do not create dozens of empty projects merely to match the proposed structure.

Create actual modules when they have a defined responsibility.

Avoid premature microservice architecture.

This is a local single-player game.

106. Domain modules

Plan for the following logical modules:

World.

Calendar.

Football.

Organizations.

Characters.

SocialGraph.

Governance.

Recruitment.

Diplomacy.

Information.

Identity.

Economy.

Matchday.

Travel.

TerraceCulture.

Infrastructure.

Community.

Institutions.

Regulations.

Media.

History.

Artifacts.

Progression.

Persistence.

Modding.

These may initially exist within fewer physical assemblies.

Module boundaries must remain explicit.

107. Domain identifiers

Use stable typed identifiers for:

Characters.

Organizations.

Clubs.

Cities.

Countries.

Fixtures.

Events.

Relationships.

Transactions.

Artifacts.

Regulations.

Do not rely on mutable display names or list indexes.

Define clear entity lifecycle rules.

108. Simulation scheduling

Design a deterministic simulation scheduler.

Potential daily progression:

Advance calendar.

Process scheduled events.

Update relevant world conditions.

Update football competitions.

Update character availability.

Process financial commitments.

Process organization activities.

Process NPC decisions.

Resolve social consequences.

Update information visibility.

Generate player-relevant notifications.

Record historical events.

Check invariants.

Stop for required player decisions.

The exact order must be documented and tested.

Avoid updating every subsystem unnecessarily on every day.

109. Decision architecture

Use explicit player commands and validated domain operations.

A player action should follow a clear lifecycle:

Request.

Validation.

Eligibility checks.

Resource checks.

Governance requirements.

Resolution.

Consequences.

Historical recording.

UI feedback.

UI controls must not bypass domain validation.

NPC actions should use compatible domain rules.

110. Randomness and reproducibility

Use controlled seeded randomness.

A simulation should be reproducible given:

Initial world state.

Content version.

Random seed.

Player commands.

Simulation version.

Avoid uncontrolled global random calls.

Document the scope of determinism and any platform-specific limitations.

111. Social graph architecture

Relationships must support sparse storage.

Do not create a complete relationship matrix between every character in the world.

Use relevant edges, inferred default relationships, and aggregate models where appropriate.

Support:

Directional relationships.

Multiple relationship dimensions.

Historical changes.

Visibility restrictions.

Relationship events.

Group-level relationships.

Individual-level relationships.

Measure memory consumption and update costs.

112. Event system

Events should be data-driven where practical.

An event definition may contain:

Stable ID.

Trigger conditions.

Eligibility conditions.

Relevant entities.

Context.

Localization keys.

Available choices.

Consequences.

Historical significance.

Information visibility.

Cooldown.

Recurrence rules.

Avoid endless repetitive random popups.

Events should emerge from actual simulation conditions whenever possible.

113. Historical storage

Maintain durable historical records.

Use structured events, snapshots, or a hybrid approach appropriate to performance and storage requirements.

Do not adopt full event sourcing merely because it sounds sophisticated.

Preserve meaningful history while preventing uncontrolled save-file growth.

114. Persistence

Support:

New campaign.

Manual save.

Autosave.

Multiple save slots.

Load.

Save metadata.

Save version.

Content version.

Migration.

Corruption detection.

Graceful failure.

Save/load must preserve all authoritative simulation state.

Test deterministic continuation after saving and loading.

Do not silently discard unsupported data.

115. Database architecture

Separate:

Static reference data.

Historical starting data.

Runtime campaign state.

Generated entities.

User modifications.

Asset metadata.

Evaluate SQLite for structured content and campaign persistence.

Use JSON where human-editable content is beneficial.

Do not choose storage formats without documenting tradeoffs.

116. Localization

Support Russian and English from the beginning.

Prepare for future languages including:

Serbian.

German.

Polish.

Spanish.

Portuguese.

Italian.

French.

Turkish.

Do not hardcode visible strings inside gameplay logic.

Support:

Unicode.

Cyrillic.

Localization keys.

Pluralization.

Date formatting.

Number formatting.

Currency formatting.

Fallback language.

Localization validation.

Do not assume translated text has the same length as English text.

117. Modding

Modding is a major long-term product requirement.

Support eventual modifications of:

Countries.

Clubs.

Competitions.

Stadiums.

Supporter organizations.

Historical relationships.

Character pools.

Events.

Regulations.

Tier lists.

Economic parameters.

Visual assets.

Audio assets.

Scenarios.

Use versioned schemas.

Support dependency validation and meaningful error reporting.

Do not allow malformed content to silently corrupt campaigns.

Steam Workshop integration is a later milestone.

PART XXVI — PERFORMANCE AND QUALITY

118. Performance goals

The game must remain responsive during long campaigns.

Measure:

Daily simulation time.

Monthly simulation time.

Annual simulation time.

Memory usage.

Save size.

Save/load duration.

UI responsiveness.

Content loading time.

Character population.

Relationship graph size.

Historical record growth.

Establish numerical performance targets after obtaining an initial baseline on the development machine.

Do not invent benchmark results.

119. Automated testing

Implement tests for:

Domain invariants.

Calendar progression.

Character aging.

Membership lifecycle.

Recruitment.

Governance.

Leadership succession.

Financial transactions.

Financial conservation.

Relationship changes.

Directional relationships.

Information visibility.

Historical persistence.

Football standings.

Promotion and relegation.

Save/load.

Content validation.

Localization.

Mod compatibility.

Test meaningful behavior, not merely constructor execution.

120. Long-term simulation testing

Create headless simulation harnesses.

Eventually test:

One day.

One month.

One season.

Five years.

Ten years.

Twenty-five years.

Fifty years.

Inspect:

Population growth.

Organization survival.

Organization creation.

Financial inflation.

Relationship distribution.

Leadership turnover.

Character aging.

Historical record growth.

World stability.

Event repetition.

Long-term gameplay diversity.

Identify degenerate states.

Examples:

Every organization becomes wealthy.

Every relationship becomes hostile.

Every organization dissolves.

No organization ever changes leadership.

Membership grows without limits.

All characters become identical.

The world becomes static after several seasons.

121. Visual verification

For every implemented major UI screen:

Launch the actual game.

Capture screenshots.

Inspect the screenshots.

Check layout.

Check text readability.

Check localization.

Check overflow.

Check interaction states.

Check empty states.

Check error states.

Check different resolutions.

A successful compilation is not visual verification.

A screenshot file existing on disk is not proof that its contents were inspected.

Do not report a visual pass unless the screenshot was actually reviewed.

122. UI interaction testing

Verify:

Navigation.

Buttons.

Selection.

Filtering.

Search.

Context menus.

Tooltips.

Keyboard input.

Time progression.

Decision dialogs.

Save/load.

Error handling.

No decorative button should pretend to be functional.

Unavailable features must be clearly identified.

PART XXVII — DEVELOPMENT ROADMAP

123. Phase 0 — Foundation and project definition

Initial objectives:

Inspect the development environment.

Establish the repository.

Document the product vision.

Create the feature matrix.

Define architecture boundaries.

Define initial domain entities.

Identify unresolved design decisions.

Establish content provenance rules.

Establish testing conventions.

Establish Git safety rules.

Prepare visual direction exploration.

Do not spend weeks producing documentation without playable progress.

124. Phase 1 — First playable vertical slice

This is the most important initial milestone.

Use one pilot country and a deliberately limited football environment.

Russia is the provisional pilot country because it is familiar to the project owner and offers relevant supporter culture mechanics.

Use verified club data where available and fictional organizations or characters where necessary.

Initial gameplay must allow the player to:

Start a new campaign.

Select or create an organization.

View its initial members.

Inspect character profiles.

View the football calendar.

Advance time.

Recruit a member.

Make a governance decision.

Receive membership income.

Spend organizational funds.

Prepare for a home match.

Organize an away trip.

Create or prepare a simple choreography.

Experience matchday consequences.

Interact with another organization.

Observe relationship changes.

Read historical records.

Save the campaign.

Reload the campaign.

Complete a coherent season.

The gameplay loop must be genuinely interactive.

Do not substitute static mock data for simulation.

125. Phase 2 — Social and organizational depth

Expand:

Character relationships.

Personal memory.

Authority.

Internal factions.

Leadership succession.

Recruitment complexity.

Regional branches.

Organizational splits.

Hidden motives.

Information uncertainty.

Financial depth.

Historical continuity.

126. Phase 3 — Football culture

Expand:

Choreography editor.

Persistent banners.

Chants.

Dynamic audio.

Fan passports.

Collectibles.

Cultural events.

Charity.

Sporting tournaments.

Historical traditions.

Player tier lists.

127. Phase 4 — World and institutions

Expand:

Global geography.

International relationships.

National teams.

Club administrations.

Ownership changes.

Regulations.

Fan ID.

International competition eligibility.

Boycotts.

Macroeconomics.

Political developments.

Long-term crises.

128. Phase 5 — Personal career mode

Deliver the individual supporter career using the existing world simulation.

Do not duplicate the organization-mode engine.

129. Phase 6 — Global content and commercial preparation

Expand:

Countries.

Competitions.

Clubs.

Supporter organizations.

Historical relationships.

Localization.

Licensed visual assets.

Audio.

Modding.

Accessibility.

Performance.

Steam integration.

Release quality assurance.

The exact phase order may be adjusted when justified by actual development results.

PART XXVIII — PROJECT MANAGEMENT AND AGENT BEHAVIOR

130. Feature tracking

Maintain a persistent feature matrix.

Every feature must have:

Stable feature ID.

Name.

Description.

Priority.

Dependencies.

Target phase.

Implementation status.

Test status.

Visual verification status where applicable.

Known limitations.

Relevant source files.

Use statuses such as:

Planned.

Designed.

In progress.

Implemented.

Tested.

Visually verified.

Accepted.

Deferred.

Blocked.

Do not label a feature accepted without satisfying its acceptance criteria.

131. Architectural decisions

Maintain architecture decision records for consequential decisions.

Each record should contain:

Context.

Decision.

Alternatives.

Tradeoffs.

Consequences.

Reconsideration conditions.

Do not create excessive documentation for trivial implementation details.

132. Git safety

Use Git from the beginning.

Before modifying an existing repository:

Inspect current status.

Inspect existing changes.

Preserve user work.

Identify the current branch.

Identify the current commit.

Never perform destructive Git operations without explicit authorization.

Do not:

Force push.

Reset user changes.

Delete unrelated files.

Rewrite shared history.

Overwrite existing project files blindly.

Create meaningful commits at coherent milestones.

Do not include credentials, personal information, or restricted assets in commits.

133. Dependency policy

Prefer:

Standard .NET functionality.

Native Godot functionality.

Small, well-maintained dependencies.

Commercially compatible licenses.

Do not introduce a dependency merely to avoid writing a small amount of straightforward code.

Document important dependency decisions.

134. Research policy

Do not invent historical facts.

Do not invent real supporter organization names.

Do not invent real alliances or rivalries and present them as verified.

Do not assume a photograph is commercially licensed.

Do not fabricate sources.

When research is incomplete:

Mark the data as unverified.

Use fictional placeholder data.

Record the missing information.

Continue with unaffected technical work.

135. Agent honesty

Never claim:

A test passed when it was not run.

A screen was visually verified when it was not inspected.

A feature works when it is only represented by placeholder UI.

A database is complete when it contains sample records.

A performance target was met without measurement.

A historical claim is verified without evidence.

A dependency is installed without checking.

A file exists without verifying it.

Clearly distinguish implemented behavior, proposed behavior, and unverified assumptions.

136. Development efficiency

Do not ask the project owner to approve every minor technical decision.

Make reversible engineering decisions independently.

Ask for approval when a decision materially affects:

Game identity.

Final art direction.

Major gameplay philosophy.

Commercial costs.

Licensing.

Destructive operations.

Significant scope changes.

Irreversible architectural commitments.

Do not repeatedly stop for unnecessary confirmation.

When blocked, continue with independent work where possible.

137. Avoid architecture-first paralysis

Do not build a giant theoretical framework before delivering a playable game.

Avoid:

Excessive interfaces.

Unnecessary abstraction layers.

Premature optimization.

Empty service classes.

Speculative infrastructure.

Generic frameworks without concrete gameplay.

Hundreds of placeholder screens.

Artificially inflated test counts.

Overengineered dependency injection.

Unnecessary distributed systems.

Every development milestone should produce something observable, testable, or playable.

PART XXIX — FIRST EXECUTION TASK

138. What to do immediately

Begin working in the current project directory.

First inspect:

Operating system.

Installed Godot versions.

Installed .NET SDK versions.

Git availability.

Existing files.

Existing repository status.

Available development tools.

Available Figma access.

Relevant environment limitations.

Do not modify unrelated projects.

Do not assume access to CONTINUUM XI.

Do not copy code or assets from other projects without explicit permission and compatibility review.

139. Create persistent project documentation

Save this specification into the project repository.

Create:

CLAUDE.md.

Master specification.

Concise game design document.

Feature matrix.

Development roadmap.

Architecture overview.

Initial domain model.

Art direction brief.

Content licensing policy.

Open design decisions register.

Test strategy.

CLAUDE.md should be concise enough to remain useful across future sessions.

It should reference the detailed documents rather than duplicating this entire specification.

140. Establish the initial technical foundation

Create the smallest coherent project structure capable of supporting the first vertical slice.

Implement initial foundations for:

Stable entity identifiers.

World state.

Game calendar.

Football clubs.

Football fixtures.

Supporter organizations.

Individual characters.

Membership.

Basic directional relationships.

Financial ledger.

Player commands.

Simulation progression.

Historical event records.

Save/load architecture.

Content validation.

Do not implement empty versions of every future subsystem.

141. Build a minimal executable simulation

Create a headless simulation that can:

Load a small fictional or verified pilot dataset.

Generate an initial campaign.

Advance the calendar.

Process membership and financial activity.

Process scheduled football fixtures.

Record organizational events.

Produce deterministic output for a fixed seed.

Add meaningful automated tests.

Run the simulation.

Inspect its output.

Report actual results.

142. Explore visual direction

Prepare three original concept directions for TERRACE.

They must be structurally different and avoid the rejected football-manager aesthetic.

Explore:

Spatial world strategy.

Illustrated urban strategy.

Character-centered organizational strategy.

Use the same gameplay situation for comparison.

Do not commit to a permanent UI shell before the project owner reviews these directions.

If actual visual rendering is available, produce screenshots or rendered mockups.

If a required visual tool is unavailable, document the limitation rather than pretending to have produced a design.

143. First checkpoint report

At the end of the first development checkpoint, provide:

Environment

Detected tools and versions.

Repository status.

Missing dependencies.

Product

Documents created.

Feature matrix summary.

Open design decisions.

Engineering

Implemented modules.

Actual gameplay behavior.

Files created or modified.

Architectural decisions.

Known limitations.

Testing

Exact commands executed.

Actual test results.

Simulation results.

Failures.

Unverified areas.

Visual direction

Concept descriptions.

Actual screenshots or mockups where available.

Design limitations.

Decisions requiring approval.

Next milestone

Specific implementation objectives.

Dependencies.

Acceptance criteria.

Main risks.

Do not give a fictional completion percentage.

Do not describe the project as production-ready.

FINAL DIRECTIVE

TERRACE must become a game with its own cultural, visual, and mechanical identity.

Its greatest strength should be the interaction between autonomous characters, organizations, football culture, social relationships, historical memory, and long-term strategic decisions.

The player should remember campaigns because of the people, relationships, crises, achievements, and traditions that emerged within them.

Build a living world first.

Make it playable early.

Preserve historical continuity.

Make decisions meaningful.

Make the interface feel like a game, not a business application.

Keep the architecture understandable.

Verify actual behavior.

Begin Phase 0 and the initial executable simulation now.

Development Environment Override

The primary development machine runs macOS.

Detect the macOS version and CPU architecture before installing dependencies.

Use macOS-compatible commands, paths, scripts, and development tools.

Use Godot 4 .NET and a compatible .NET SDK.

Support both Intel and Apple Silicon where practical.

Detect the installed Godot application and its executable path.

Inspect available MCP integrations, including Godot and Figma.

Do not assume Windows-specific tooling is available.

Keep the simulation core platform-independent.

Windows remains the primary commercial release target, with macOS support where practical.

Perform initial runtime and visual verification on macOS.

Do not claim Windows compatibility until actual Windows builds have been tested.
