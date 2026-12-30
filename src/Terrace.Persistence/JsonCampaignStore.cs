using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Terrace.Core;

namespace Terrace.Persistence;

public sealed partial class JsonCampaignStore
{
    /// <summary>
    /// Versions 17-38 are written only by campaigns that hold the records they add; see the constants below.
    /// Version 16 adds time-stamped career progression, membership requests, and personal Fan ID.
    /// Version 15 adds the supporter career, personal trips and independent passport stamps.
    /// Version 14 adds a regional economy and a dated depot crisis with selectable responses.
    /// Version 13 adds club ownership transitions, fictional identification rules, licensing reviews and boycotts.
    /// Version 12 adds geographic identities, international programs, national fixtures, and countries on passport stamps.
    /// Version 11 adds supporter community events, their collectible archive, and organization-owned player tier lists.
    /// Version 10 adds chant preparations, performances, and organizations' chant traditions.
    /// Version 9 adds stand designs, banner artifacts, passports, grounds, and design terms on confirmed choreographies.
    /// Versions 1-8 remain readable without inventing cultural artifacts or past attendance.
    /// Version 8 adds regional branches and financial oversight: organization and character localities, an organization's seat,
    /// branch links (with autonomy, requests, refused proposals, and split), refused founding proposals, restricted funds, budget
    /// expense payments, and financial reviews. Versions 1-7 load with none of them (localities fall back to the club's city).
    /// Version 7 adds recruitment and governance: supporter backgrounds, character beliefs, membership candidacies, policy
    /// disputes with declared stances, and leadership decisions. Versions 1-6 load with none of them.
    /// Version 6 adds the Relationship Iceberg: relationship facts, hidden motives, information leads, and each organization's
    /// knowledge claims, plus optional history visibility, event counterparts, knowledge-gated choices, and effect durations.
    /// Version 5 adds choreographies, choreography proposals, and organization-to-organization relationships. Version 4 added
    /// league seasons (participants, fixture IDs, completion state). Version 3 added matchday plans. Versions 1-4 remain readable:
    /// 1-3 load with no season (their fixtures are kept as saved and no season fixtures are injected) and 1-4 load with no
    /// choreography or organization relationship. Builds that only understand a lower version reject newer saves instead of
    /// silently dropping paid commitments or relationship state.
    /// </summary>
    public const int StandardFormatVersion = 16;
    internal const int YearlyExchangeFormatVersion = 17;
    internal const int FanzineFormatVersion = 18;
    internal const int HeadquartersFormatVersion = 19;
    internal const int BannerRestorationFormatVersion = 20;
    internal const int CareerContinuationFormatVersion = 21;
    /// <summary>
    /// Version 22 adds headquarters room improvements: dated fit-out projects and their payments. It is written only when a
    /// campaign has recorded one; every other campaign keeps the version it had, and versions 1-21 load with no improvement.
    /// </summary>
    internal const int HeadquartersImprovementFormatVersion = 22;
    /// <summary>
    /// Version 23 adds cancelled away travel: a matchday plan's cancellation date, refund, refund payment and record. It is
    /// written only when a campaign holds a cancelled plan; every other campaign keeps the version it had, and versions 1-22
    /// load with no cancellation and reject one.
    /// </summary>
    internal const int AwayTravelCancellationFormatVersion = 23;
    internal const int StandTransformFormatVersion = 24;
    internal const int RegionalEconomyFormatVersion = 25;
    internal const int SupporterIdentityFormatVersion = 26;
    internal const int SerrandiaPyramidFormatVersion = 27;
    internal const int CareerDutyFormatVersion = 28;
    internal const int LayerIdentityFormatVersion = 29;
    internal const int MirrorFormatVersion = 30;
    /// <summary>Earlier versions have no withdrawn solo displays. A v31 reader retains the original print and debit.</summary>
    internal const int ChoreographyCancellationFormatVersion = 31;
    internal const int WorkScheduleFormatVersion = 32;
    internal const int HouseholdBudgetFormatVersion = 33;
    internal const int SponsorshipFormatVersion = 34;
    internal const int MatchDebriefFormatVersion = 35;
    internal const int LapsedMotionFormatVersion = 36;
    internal const int VeteranStoryFormatVersion = 37;
    internal const int AwayDayFormatVersion = 38;
    internal const int OpeningFormatVersion = 39;
    internal const int EditionFormatVersion = 40;
    internal const int AccessPolicyFormatVersion = 41;
    internal const int PressFormatVersion = 42;
    internal const int CircuitFormatVersion = 43;
    internal const int CountryFormatVersion = 44;
    internal const int CityVisitFormatVersion = 45;
    internal const int CityReservationFormatVersion = 46;
    internal const int LayerNameFormatVersion = 47;
    internal const int ItineraryFormatVersion = 48;
    internal const int LinkedFormatVersion = 49;
    internal const int LocalMosaicFormatVersion = 50;
    internal const int GuestAdmissionFormatVersion = 51;
    internal const int PersonalRefundFormatVersion = 52;
    internal const int NameplateVersion = 53;
    internal const int CourtFormatVersion = 54;
    internal const int OfficialLettersFormatVersion = 55;
    internal const int SecondSectorFormatVersion = 56;
    internal const int SelfRecordVersion = 57;
    internal const int GoodsFormatVersion = 58;
    internal const int CharityFormatVersion = 59;
    internal const int WorkshopProjectFormatVersion = 60;
    internal const int TicketGiftFormatVersion = 61;
    internal const int PublicationFormatVersion = 62;
    internal const int HeadquartersCaseFormatVersion = 63;
    internal const int RegionalReviewVersion = 64;
    internal const int DesignCommissionFormatVersion = 65;
    internal const int PrintSupplierFormatVersion = 66;
    internal const int MatchChronicleFormatVersion = 67;
    internal const int SandboxFormatVersion = 68;
    internal const int SymbolFormatVersion = 69;
    internal const int AwayShiftFormatVersion = 70;
    internal const int JointCoverFormatVersion = 71;
    internal const int SportingMemoryVersion = 72;
    internal const int HandoverFormatVersion = 73;
    internal const int SocietyVersion = 74;
    internal const int SectionContactVersion = 75;
    internal const int SectionPrintVersion = 76;
    internal const int LifeChapterVersion = 77;
    internal const int MotifVersion = 78;
    internal const int ShirtFormatVersion = 79;
    internal const int CivicLifeVersion = 80;
    internal const int GroundTransferVersion = 81;
    internal const int TypefaceVersion = 82;
    internal const int CoastVersion = 83;
    internal const int ResaleVersion = 84;
    internal const int TrustVersion = 85;
    internal const int RoomVersion = 86;
    internal const int FollowingVersion = 87;
    internal const int ConversationVersion = 88;
    internal const int OriginVersion = 89;
    internal const int IndependentRoleVersion = 90;
    internal const int DepotPlacementVersion = 91;
    internal const int HouseholdMoveVersion = 92;
    internal const int PrintStayVersion = 93;
    internal const int PrintLessonsVersion = 94;
    internal const int PantryVersion = 95;
    internal const int StandDebateVersion = 96;
    internal const int StandReliefVersion = 97;
    internal const int TerraceMandateVersion = 98;
    internal const int HarbourVersion = 99;
    internal const int MatchGrantVersion = 100;
    internal const int SocietyPauseVersion = 101;
    internal const int ContinuityVersion = 102;
    internal const int GateContributionVersion = 103;
    internal const int ReaderResponseVersion = 104;
    internal const int FeaturedColumnVersion = 105;
    internal const int PortfolioVersion = 106;
    internal const int ReaderReactionVersion = 107;
    internal const int StandCopyVersion = 108;
    internal const int QuestionVersion = 109;
    internal const int FilmVersion = 110;
    internal const int LeaseReviewVersion = 111;
    internal const int CharterVersion = 112;
    internal const int LoyaltyVersion = 113;
    internal const int NationalFollowingVersion = 114;
    internal const int InterruptedVersion = 115;
    internal const int ReturnVersion = 116;
    internal const int MillhavenVersion = 117;
    internal const int ReaderVersion = 118;
    internal const int MatchbookVersion = 119;
    internal const int StandCompactVersion = 120;
    internal const int ArchiveLetterVersion = 121;
    internal const int ImprintVersion = 122;
    internal const int FleetbogenVersion = 123;
    internal const int OralHistoryVersion = 124;
    internal const int CivilPostingVersion = 125;
    internal const int OfficePreferenceVersion = 126;
    internal const int PortfolioLessonVersion = 127;
    internal const int ParcelNoticeVersion = 128;
    internal const int PersonalLetterVersion = 129;
    internal const int RepairVersion = 130;
    internal const int WitnessPageVersion = 131;
    internal const int ParallelTextVersion = 132;
    internal const int CommunityPrintVersion = 133;
    internal const int BilingualProofVersion = 134;
    internal const int TwinEditionVersion = 135;
    internal const int EditionNetworkVersion = 136;
    internal const int JointDriveVersion = 137;
    internal const int AwayBylineVersion = 138;
    internal const int MesaoriaVersion = 139;
    internal const int RotationCardVersion = 140;
    internal const int DerbyCaptionsVersion = 141;
    internal const int TurnaVersion = 142;
    internal const int VatraVersion = 143;
    internal const int KitExchangeVersion = 144;
    internal const int FiligranaVersion = 145;
    internal const int GateCollectionVersion = 146;
    internal const int CarmelVersion = 147;
    internal const int PassingVersion = 148;
    internal const int VarzeaVersion = 149;
    internal const int BenchVersion = 150;
    internal const int ZellijVersion = 151;
    internal const int GuestPetitionVersion = 152;
    internal const int HomeBookVersion = 153;
    internal const int HomeAccessVersion = 154;
    internal const int HomePriceVersion=155;
    internal const int BoycottChoiceVersion=156;
    internal const int GateReviewVersion=157;
    internal const int StepFreeVersion=158;
    internal const int GuestReissueVersion=159;
    internal const int HomeExchangeVersion=160;
    internal const int FollowUpVersion=161;
    internal const int WelcomeVersion=162;
    internal const int IntervalVersion=163;
    internal const int MemorySourceVersion=164;
    internal const int ScarfVersion=165;
    internal const int MendVersion=166;
    internal const int BannerCrewVersion=167;
    internal const int GoodsBenchVersion=168;
    internal const int GoodsDepositVersion=169;
    internal const int BannerCutVersion=170;
    internal const int BannerFlagVersion=171;
    internal const int GoodsDelayVersion=172;
    internal const int VenueAdaptationVersion=173;
    internal const int ArtPitchVersion=174;
    internal const int ArtPatronVersion=175;
    internal const int GuestShowVersion=176;
    internal const int GoodsTributeVersion=177;
    internal const int GroupMarkVersion=178;
    internal const int WireVersion = 179;
    internal const int NewsroomVersion = 180;
    internal const int SeriesVersion = 181;
    internal const int StandPressVersion = 182;
    internal const int CivicPlaceVersion = 183;
    internal const int ShirtSupplyVersion = 184;
    internal const int PosterVersion = 185;
    internal const int ProgrammeVersion = 186;
    internal const int InterestVersion = 187;
    internal const int SharingVersion = 188;
    internal const int PortraitVersion = 189;
    internal const int FormerHomeVersion = 190;
    internal const int PersonalNamesVersion = 191;
    internal const int StockRangeVersion = 192;
    internal const int ConsignmentVersion = 193;
    internal const int EditionTermsVersion = 194;
    internal const int ShopPriceVersion = 195;
    internal const int PrintTradeVersion = 196;
    internal const int PrintDeedVersion = 197;
    internal const int FestivalVersion = 198;
    internal const int PrintDuelVersion = 199;
    internal const int PrintLetterVersion = 200;
    internal const int FestivalPledgeVersion = 201;
    internal const int PracticeAdviceVersion = 202;
    internal const int FolioVersion = 203;
    internal const int LeavingVersion = 204;
    internal const int SupporterStartVersion = 205;
    internal const int ReturnPartnerVersion = 206;
    internal const int PetitionVersion = 207;
    internal const int DepartureVersion = 208;
    internal const int EarnedPostingVersion = 209;
    internal const int IntroductionVersion = 210;
    // Read the short-lived explicit shift format. Shifts are journal entries,
    // just like city notices. Other features still select the writer version.
    internal const int ShiftVersion = 211;
    internal const int GateRefitVersion = 212;
    internal const int AffiliationSharingVersion = 213;
    internal const int PrivateParticularsVersion = 214;
    internal const int BallotInstructionVersion = 215;
    internal const int SharedReflectionVersion = 216;
    internal const int NameSpellingVersion = 217;
    internal const int FormerTownVersion = 218;
    internal const int JointCallVersion = 219;
    internal const int StandPetitionVersion = 220;
    internal const int PrintConcernVersion = 221;
    internal const int DissentVersion = 222;
    internal const int RedressVersion = 223;
    internal const int StandOpeningVersion = 224;
    internal const int ArchiveVisitVersion = 225;
    internal const int TestimonyVersion = 226;
    internal const int ReopenedTableVersion = 227;
    internal const int CivicRatesVersion = 228;
    internal const int GateDiscussionVersion = 229;
    internal const int CoastReplyVersion = 230;
    internal const int ExchangeListingVersion = 231;
    internal const int DistrictVersion = 232;
    internal const int CupSlotVersion = 233;
    internal const int FamilyReadingVersion = 234;
    internal const int DeskVersion = 235;
    internal const int ClubLetterVersion = 236;
    internal const int CrossingVersion = 237;
    internal const int WharfPlanVersion = 238;
    internal const int WharfQueueVersion = 239;
    internal const int EventTeamVersion = 240;
    internal const int OpeningVersion = 241;
    internal const int SeasonNoteVersion = 242;
    internal const int FoodAppealVersion = 243;
    internal const int DivisionAppealVersion = 244;
    internal const int ScoreDeskVersion = 245;
    internal const int MorningReturnVersion = 246;
    internal const int RailPairVersion = 247;
    internal const int RecordingVoteVersion = 248;
    internal const int CameraOnlyVersion = 249;
    internal const int CrewProposalVersion = 250;
    internal const int TrialHostingVersion = 251;
    internal const int InvitationVersion = 252;
    internal const int InvitationReturnVersion = 253;
    internal const int SportsHallVersion = 254;
    internal const int HallAssessmentVersion = 255;
    internal const int HallInvitationVersion = 256;
    internal const int KitReportVersion = 257;
    internal const int CourtPurposeVersion = 258;
    internal const int FoodCallVersion = 259;
    internal const int GoodsThanksVersion = 260;
    internal const int TicketMeetingVersion = 261;
    internal const int AssemblyUnionVersion = 262;
    internal const int PricePartnershipVersion = 263;
    internal const int TrialMatchVersion = 264;
    internal const int FlagReferenceVersion = 265;
    internal const int AdmissionArticleVersion = 266;
    internal const int HomeReferenceVersion = 267;
    internal const int ProgrammeOrderVersion = 268;
    internal const int ReviewMandateVersion = 269;
    internal const int StandSchoolVersion = 270;
    internal const int LocalCharterVersion = 271;
    internal const int CityExchangeVersion = 272;
    internal const int NationalPageVersion = 273;
    internal const int ReturnExchangeVersion = 274;
    internal const int SeasonSheetVersion = 275;
    internal const int CoastTicketVersion = 276;
    internal const int ShieldVersion = 277;
    internal const int NationsVersion = 278;
    internal const int RivalColumnVersion = 279;
    internal const int CupRulingVersion = 280;
    internal const int ColumnLetterVersion = 281;
    internal const int BookingReferencesVersion = 282;
    internal const int AidReturnVersion = 283;
    internal const int GroupReadingVersion = 284;
    internal const int NamedEditorsVersion = 285;
    internal const int WorkshopRotaVersion = 286;
    internal const int DeskReturnVersion = 287;
    internal const int MeetingResponseVersion = 288;
    internal const int VoiceChoiceVersion = 289;
    internal const int ClubPrintVersion = 290;
    internal const int LocalAllocationVersion = 291;
    internal const int PortReviewVersion = 292;
    internal const int CharterMotionVersion = 293;
    internal const int CharterReplyVersion = 294;
    internal const int CoastMoveVersion = 295;
    internal const int ElectionLettersVersion = 296;
    internal const int LetterVoteVersion = 297;
    internal const int HomeMandateVersion = 298;
    internal const int TrialSiteVersion = 299;
    internal const int ReadingSeasonVersion = 300;
    internal const int GuestEditionVersion = 301;
    internal const int NorhavenRegisterVersion = 302;
    internal const int SharedHostVersion = 303;
    internal const int RegionalCivicVersion = 304;
    internal const int EditorsReturnVersion = 305;
    internal const int ReaderCopyVersion = 306;
    internal const int CourtMoveVersion = 307;
    internal const int ReunionVersion = 308;
    internal const int AwayStayVersion = 309;
    internal const int PlannedRestVersion = 310;
    internal const int SingleSundayVersion = 311;
    internal const int VolunteerEveningVersion = 312;
    internal const int ClubMaterialsVersion = 313;
    internal const int TravelShiftVersion = 314;
    internal const int CarriedPrintVersion = 315;
    internal const int MovedReviewVersion = 316;
    internal const int LiningVersion = 317;
    internal const int ReprintVersion = 318;
    internal const int StandBallotVersion = 319;
    internal const int PrintedBylineVersion = 320;
    internal const int ReadingReserveVersion = 321;
    internal const int ReturnVisitVersion = 322;
    internal const int FestivalRecollectionVersion = 323;
    public const int CurrentFormatVersion = FestivalRecollectionVersion;

    private static bool UsesTypefaces(WorldState world) => world.StandDesigns.Any(d =>
        d.Revisions.Any(r => r.Layers.Any(l => l.Typeface != StandTypeface.Campaign)));

    private const string AwayTravelLedgerCategory = "Away travel";
    private const string MatchdayPlanConfirmedHistoryType = "MatchdayPlanConfirmed";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true
    };

    // First match wins. Retain the precedence of the historical format checks:
    // old saves use the lowest compatible schema until new evidence is recorded.
    private static int RequiredFormat(WorldState world)
    {
        if (world.InternationalPrograms.Any(p=>p.Festival?.Recollection!=null)) return FestivalRecollectionVersion;
        if (world.Career?.Keepsakes?.Exists(k => k.Source?.Kind == MatchMemoryKind.ReturnVisit) == true) return ReturnVisitVersion;
        if (world.ProgrammeOrders.Exists(o => o.Reserve != null)) return ReadingReserveVersion;
        if (world.FanzineIssues.Exists(issue => issue.Byline != null)) return PrintedBylineVersion;
        if (world.Career?.StandBallots is { Count: > 0 }) return StandBallotVersion;
        if (world.MotifReviews.Exists(m => m.Reprint != null)) return ReprintVersion;
        if (world.History.Exists(h=>h.Type==RepairLining.Evidence)) return LiningVersion;
        if (world.StandDebates.Any(d => d.Entries.Any(e => e.Reply == StandReply.MoveReview))) return MovedReviewVersion;
        if (world.SectionPrints.Any(p => p.Carry != null)) return CarriedPrintVersion;
        if (world.History.Exists(h => h.Type == SeasonOffice.OnShift)) return TravelShiftVersion;
        if (world.Choreographies.Any(c => c.ClubPayment != null)) return ClubMaterialsVersion;
        if (world.VolunteerEvenings.Count != 0) return VolunteerEveningVersion;
        if (world.Career?.Activities.Any(a=>a.Kind==PersonalActionKind.SingleSunday)==true) return SingleSundayVersion;
        if (world.Career?.RestPlans!=null) return PlannedRestVersion;
        if (world.Career?.Trips.Exists(t => t.Stay != null) == true) return AwayStayVersion;
        if (world.Career?.Commitments.Any(c => c.Reunion != null) == true) return ReunionVersion;
        if (world.Career?.CityVisits?.Exists(v => v?.SaturdayFixture != null) == true) return CourtMoveVersion;
        if (world.Career?.Commitments.Any(a=>a.Copy!=null)==true) return ReaderCopyVersion;
        if (world.TwinEditions.Exists(i=>i.Return!=null)) return EditorsReturnVersion;
        if (world.CircuitOrigin != null && world.CivicLife.Count != 0) return RegionalCivicVersion;
        if (world.History.Exists(CommunityHosting.WithHomeVisit)) return SharedHostVersion;
        if (world.NorthernFile!=null) return NorhavenRegisterVersion;
        if (world.Career?.GuestCard!=null || world.Career?.GuestTickets!=null) return GuestEditionVersion;
        if (world.ArchiveVisits.Exists(v=>v.Answer?.Concession!=null)) return ReadingSeasonVersion;
        if (world.ClubTransitions.Any(t=>t.TrialSite!=null)) return TrialSiteVersion;
        if (world.HomeMandates.Count>0) return HomeMandateVersion;
        if (world.LetterVotes.Count>0) return LetterVoteVersion;
        if (world.LeadershipDecisions.Any(d=>d.Outcome?.Election?.Letters!=null)) return ElectionLettersVersion;
        if (world.Career?.Moves?.Any(m=>m?.Overseas()==true)==true) return CoastMoveVersion;
        if (world.CharterMotions.Any(m=>m.Reply!=null)) return CharterReplyVersion;
        if (world.CharterMotions.Count>0) return CharterMotionVersion;
        if (world.NorthportLease?.Review!=null) return PortReviewVersion;
        if (world.HasLocalGates) return LocalAllocationVersion;
        if (world.GroupMarks.Exists(m=>m.ClubPrint!=null)) return ClubPrintVersion;
        if (world.Career?.Trips.Exists(t=>t.Voice!=null)==true) return VoiceChoiceVersion;
        if (world.History.Exists(h=>h.Response!=null)) return MeetingResponseVersion;
        if (world.Opening?.Kind==OpeningKind.Pause || world.StandDebates.Exists(d=>d.ReturnDesk!=null)) return DeskReturnVersion;
        if (world.Career?.Postings?.Exists(p=>p.CoverProof!=null)==true) return WorkshopRotaVersion;
        if (world.StandDebates.Exists(d=>d.Entries.Any(e=>e.NamedOnly))) return NamedEditorsVersion;
        if (world.CommunityEvents.Exists(e=>e.Team?.Recording?.Reading!=null)) return GroupReadingVersion;
        if (world.CommunityEvents.Exists(e=>e.Team?.Jobs.Any(j=>j.FollowUp!=null)==true)) return AidReturnVersion;
        if (world.ProgrammeOrders.Exists(o=>o.References!=null)) return BookingReferencesVersion;
        if (world.TwinEditions.Exists(i=>i.Column!=null)) return ColumnLetterVersion;
        if (world.StandDebates.Exists(d=>d.Ruling!=null)) return CupRulingVersion;
        if (world.StandDebates.Exists(d=>d.Column!=null)) return RivalColumnVersion;
        if (world.Nations!=null) return NationsVersion;
        if (world.InternationalPrograms.Exists(p=>p.Shield!=null)) return ShieldVersion;
        if (world.Career?.Trips.Exists(t=>t.Passage!=null)==true) return CoastTicketVersion;
        if (world.CommunityEvents.Exists(e=>e.Team?.Jobs.Any(j=>j.Supplement!=null)==true)) return SeasonSheetVersion;
        if (world.ArchiveVisits.Exists(v => v.EarlierVisit.HasValue)) return ReturnExchangeVersion;
        if (world.Career?.Trips.Exists(t => t.Interval?.Programme != null) == true) return NationalPageVersion;
        if (world.Career?.CityExchanges != null) return CityExchangeVersion;
        if (world.Sandbox?.Countries.Any(c => c.Ends.Any(e => e.Charter != null)) == true) return LocalCharterVersion;
        if (world.StandSchools.Count > 0) return StandSchoolVersion;
        if (world.FinancialReviews.Any(r => r.Mandate != null)) return ReviewMandateVersion;
        if (world.ProgrammeOrders.Count > 0) return ProgrammeOrderVersion;
        if (world.MembershipCandidacies.Any(b => b.Recommendation?.Home != null)) return HomeReferenceVersion;
        if (world.MembershipCandidacies.Any(b => b.Article != null)) return AdmissionArticleVersion;
        if (world.ChoreographyProposals.Any(p=>p.Reference!=null)) return FlagReferenceVersion;
        if (world.ClubTransitions.Any(t=>t.Credentials.Any(c=>c.TrialMatch!=null))) return TrialMatchVersion;
        if (world.HomePricePlans.Values.Any(i=>world.MatchdayPlans[i].AdmissionVote?.Partnership!=null)) return PricePartnershipVersion;
        if (world.Unions.Count>0) return AssemblyUnionVersion;
        if (world.HomePricePlans.Values.Any(i=>world.MatchdayPlans[i].AdmissionVote?.Meeting!=null)) return TicketMeetingVersion;
        if (world.GoodsRuns.Exists(r=>r.Thanks!=null)) return GoodsThanksVersion;
        if (world.FoodCalls.Count>0) return FoodCallVersion;
        if (world.Career?.Charity?.Auctions.Exists(a => a.Purpose != CourtPurpose.AnyClass) == true) return CourtPurposeVersion;
        if (world.Career?.KitReports != null) return KitReportVersion;
        if (world.Career?.Sport?.Exists(s => s?.Meet != null) == true) return HallInvitationVersion;
        if (world.Career?.Sport?.Exists(s => s?.Assessment != null) == true) return HallAssessmentVersion;
        if (world.Career?.Sport?.Exists(s => s?.Hall != null) == true) return SportsHallVersion;
        if (world.History.Exists(h => h.Type == ClubInvitations.FollowUp)) return InvitationReturnVersion;
        if (world.History.Exists(h => ClubInvitations.IsAnswer(h.Type))) return InvitationVersion;
        if (world.History.Exists(IsHostedTrial)) return TrialHostingVersion;
        if (world.CommunityEvents.Exists(e=>e.Team?.Recording is {Archive:not null} or {Aid:not null})) return CrewProposalVersion;
        if (world.CommunityEvents.Exists(e=>e.Team?.Jobs.Any(j=>j.CameraOnly!=null)==true)) return CameraOnlyVersion;
        if (world.CommunityEvents.Exists(e=>e.Team?.Recording!=null)) return RecordingVoteVersion;
        if (world.MatchdayPlans.Exists(p=>p.OptionId==RailPair.Id)) return RailPairVersion;
        if (world.Career?.Trips.Exists(t=>t.Morning!=null)==true) return MorningReturnVersion;
        if (world.Career?.AwayDays?.Exists(d=>d.Choice==AwayDayChoice.ScoreDesk)==true) return ScoreDeskVersion;
        if (world.CommunityEvents.Exists(e=>e.Team?.Jobs.Any(j=>j.Appeal!=null)==true)) return DivisionAppealVersion;
        if (world.RestrictedFunds.Any(f=>f.PurposeId==DepotPantry.Appeal)) return FoodAppealVersion;
        if (world.SeasonNotes.Count>0) return SeasonNoteVersion;
        if (world.Opening!=null) return OpeningVersion;
        if (world.CommunityEvents.Exists(e=>e.Team!=null)) return EventTeamVersion;
        if (world.Career?.Trips.Exists(t=>t.StepFree!=null)==true) return WharfQueueVersion;
        if (world.OldEnd?.Hearing!=null) return WharfPlanVersion;
        if (world.Career?.Trips.Exists(t=>t.Crossing!=null)==true) return CrossingVersion;
        if (world.Career?.ClubLetters!=null) return ClubLetterVersion;
        if (world.ReadingDesk!=null) return DeskVersion;
        if (world.Career?.Descriptions?.Any(c=>c.Family!=null)==true) return FamilyReadingVersion;
        if (world.Interruption?.Saturday!=null) return CupSlotVersion;
        if (world.PortDistricts.Count>0) return DistrictVersion;
        if (world.GoodsRuns.Exists(r=>r.Stall?.Listing!=null)) return ExchangeListingVersion;
        if (world.TwinEditions.Exists(i=>i.Reply!=null)) return CoastReplyVersion;
        if (world.History.Exists(h=>h.Type==GateDiscussion.Type)) return GateDiscussionVersion;
        if (world.CivicLife.FirstOrDefault()?.Charter?.Custom()==true) return CivicRatesVersion;
        if (world.PrintStay?.Delayed(world)==true) return ReopenedTableVersion;
        if (HasStandTestimony(world)) return TestimonyVersion;
        if (world.ArchiveVisits.Count!=0) return ArchiveVisitVersion;
        if (world.Career?.StartAs?.IsStandOpening()==true) return StandOpeningVersion;
        if (world.RegionalBranches.Count>0 && world.History.Exists(BranchRedress.Signed)) return RedressVersion;
        if (world.Career?.Commitments.Any(a=>a.Reason==DepartureReason.Mandate)==true) return DissentVersion;
        if (world.TwinEditions.Exists(i=>i.Home.Concern!=null || i.Guest.Concern!=null)) return PrintConcernVersion;
        if (world.PolicyDisputes.Any(q=>q.Petition!=null)) return StandPetitionVersion;
        if (world.StandMinutes.Any(m=>m.Pair!=null)) return JointCallVersion;
        if (world.Career?.Origin?.FormerTown!=null) return FormerTownVersion;
        if (world.Career?.Descriptions?.Any(r=>r.Description?.PrivateNames?.HasVariants==true)==true) return NameSpellingVersion;
        if (world.Career?.Descriptions?.Any(r=>r.Reflection!=null)==true) return SharedReflectionVersion;
        if (world.Career?.Descriptions?.Any(r=>r.View?.InstructBallot==true)==true) return BallotInstructionVersion;
        if (world.Career?.LastParticulars!=null) return PrivateParticularsVersion;
        if (world.Career?.Sharing?.HasAffiliations==true) return AffiliationSharingVersion;
        if (world.OldEnd?.Refit!=null) return GateRefitVersion;
        if (world.Career?.Commitments.Any(a=>a.Lead!=null)==true) return IntroductionVersion;
        if (world.Career?.Postings?.Any(a=>a.Work!=null)==true) return EarnedPostingVersion;
        if (world.Career?.Commitments.Any(a=>a.Reason!=null)==true) return DepartureVersion;
        if (world.Career?.Commitments.Any(a=>a.Petition!=null)==true) return PetitionVersion;
        if (world.Career?.Commitments.Any(a=>a.Partner!=null)==true) return ReturnPartnerVersion;
        if (world.Career?.StartAs!=null) return SupporterStartVersion;
        if (world.Career?.Farewells is {Count:>0}) return LeavingVersion;
        if (world.Career?.Folios is {Count:>0}) return FolioVersion;
        if (world.History.Any(h=>h.Type==PracticeConversation.Evidence)) return PracticeAdviceVersion;
        if (world.InternationalPrograms.Any(p=>p.Festival?.Pledge!=null)) return FestivalPledgeVersion;
        if (world.Career?.PrintLetters!=null) return PrintLetterVersion;
        if (world.InternationalPrograms.Any(p=>p.Festival?.Kind==FestivalKind.PrintDuel)) return PrintDuelVersion;
        if (world.InternationalPrograms.Any(p=>p.Festival!=null)) return FestivalVersion;
        if (world.Career?.Press?.Publication?.Any(e=>e.Deed!=null)==true) return PrintDeedVersion;
        if (world.Career?.Press?.Publication?.Any(e=>e.Trade!=null)==true) return PrintTradeVersion;
        if (world.GoodsRuns.Exists(r=>r.Markdown!=null)) return ShopPriceVersion;
        if (world.GoodsRuns.Exists(r=>r.Limited || r.Reservation!=null)) return EditionTermsVersion;
        if (world.GoodsRuns.Exists(r=>r.Stall!=null)) return ConsignmentVersion;
        if (world.GoodsRuns.Exists(r=>r.Proof.RequiresNewStockFormat()) ||
            world.WorkshopProjects.Exists(e=>e.Proof?.RequiresNewStockFormat()==true)) return StockRangeVersion;
        if (world.Career?.Descriptions?.Any(r=>r.Description?.PrivateNames!=null)==true) return PersonalNamesVersion;
        if (world.Career?.Descriptions?.Any(r=>r.Description?.HasOrigins==true)==true) return FormerHomeVersion;
        if (world.Career?.Portraits!=null) return PortraitVersion;
        if (world.Career?.Sharing!=null) return SharingVersion;
        if (world.Career is { } profile && (profile.InterestSessions!=null ||
            profile.Aims?.Any(a=>a.Aim>CareerAim.Return)==true)) return InterestVersion;
        if (world.Career?.Programmes != null) return ProgrammeVersion;
        if (world.GoodsRuns.Exists(r=>r.Proof.Kind==GoodsKind.Poster)) return PosterVersion;
        if (world.Career?.ShirtTransfers?.Any(t => t.Comparison != null) == true) return ShirtSupplyVersion;
        if (world.Career?.CityVisits?.Any(v => CivicPlace.For(v.Activity) != null) == true) return CivicPlaceVersion;
        if (world.Career?.Press?.Publication?.Any(e => e.Contract?.Supplier == PrintSupplier.StandPress) == true) return StandPressVersion;
        if (world.Career?.Press?.Publication?.Any(e => e.Series != null) == true) return SeriesVersion;
        if (world.Wire?.Staffed != null) return NewsroomVersion;
        if (world.Wire != null) return WireVersion;
        if (world.GroupMarks.Count > 0) return GroupMarkVersion;
        if (world.GoodsRuns.Exists(r=>r.Tribute!=null)) return GoodsTributeVersion;
        if (world.GuestShows.Count > 0) return GuestShowVersion;
        if (world.Career?.DesignCommissions?.Any(j=>j.Terms.Issuer!=ArtIssuer.Group)==true) return ArtPatronVersion;
        if (world.Career?.DesignCommissions?.Any(j=>j.Terms.Pitch!=null)==true) return ArtPitchVersion;
        if (world.WorkshopProjects.Exists(e=>e.Adaptation!=null)) return VenueAdaptationVersion;
        if (world.GoodsRuns.Exists(r=>r.Delay!=null)) return GoodsDelayVersion;
        if (world.Banners.Count>0 && world.History.Any(h=>h.Type=="BannerBooked" && h.RelatedEntityIds.Count==4))
            return BannerFlagVersion;
        if (world.Banners.Any(b=>b.Cut!=null)) return BannerCutVersion;
        if (world.GoodsRuns.Exists(r=>r.Deposit!=null)) return GoodsDepositVersion;
        if (world.GoodsRuns.Exists(r=>r.Bench!=null)) return GoodsBenchVersion;
        if (world.Banners.Any(b=>b.Appearances.Any(a=>a.Assigned!=null))) return BannerCrewVersion;
        if (world.Career?.Trips.Exists(t=>t.Scarf?.Repair!=null)==true) return MendVersion;
        if (world.Career?.Trips.Exists(t=>t.Scarf!=null)==true) return ScarfVersion;
        if (world.Career?.Keepsakes?.Exists(k=>k.Source!=null)==true) return MemorySourceVersion;
        if (world.Career?.Trips.Exists(t=>t.Interval!=null)==true) return IntervalVersion;
        if (world.Career?.Trips.Exists(t=>t.Welcome!=null)==true) return WelcomeVersion;
        if (world.Choreographies.Any(c=>c.FollowUp!=null)) return FollowUpVersion;
        if (world.Career?.Trips.Exists(t=>t.Place!=null)==true || world.MatchdayPlans.Exists(p=>p.Place!=null))
            return HomeExchangeVersion;
        if (world.GuestSectors.Values.Any(p=>p.Orders.Exists(o=>o.Change!=null))) return GuestReissueVersion;
        if (world.GuestSectors.Values.Any(p=>p.Orders.Exists(o=>o.Platform!=null))) return StepFreeVersion;
        if (IncludesGateReview(world)) return GateReviewVersion;
        if (world.Career?.Trips.Exists(t=>t.Pledge!=null)==true) return BoycottChoiceVersion;
        if (world.HomePricePlans.Count>0) return HomePriceVersion;
        if (world.Career is { } player && (player.HomeBooks!=null && world.CircuitOrigin==null ||
            player.Trips.Exists(t=>t.Venue==MatchdayVenue.Home && PersonalRefund.Closed(t)))) return HomeAccessVersion;
        if (world.Career?.HomeBooks!=null) return HomeBookVersion;
        if (world.GuestSectors.Values.Any(p=>p.Petition!=null)) return GuestPetitionVersion;
        if (world.Career?.OralHistory?.Exists(p=>p.Edition==OralEdition.BootSizes)==true) return KitExchangeVersion;
        if (world.CircuitOrigin?.Key==LeagueCalendar.Zellij) return ZellijVersion;
        if (world.CircuitOrigin?.Key==LeagueCalendar.Varzea)
            return world.Career?.OralHistory?.Exists(p=>p.Edition==OralEdition.BenchInvitation)==true ? BenchVersion : VarzeaVersion;
        if (world.CircuitOrigin?.Key==LeagueCalendar.Carmel)
            return world.Career?.CityVisits?.Exists(v=>OralLeaf.Thursday(v.Activity,v.On))==true ? PassingVersion : CarmelVersion;
        if (world.CircuitOrigin?.Key==LeagueCalendar.Filigrana)
            return world.TwinEditions.Any(i=>GateCollection.Contact(world,i.Home.Group,i.Guest.Group)!=null)
                ? GateCollectionVersion : FiligranaVersion;
        if (world.CircuitOrigin?.Key==LeagueCalendar.Vatra) return VatraVersion;
        if (world.CircuitOrigin?.Key==LeagueCalendar.Turna) return TurnaVersion;
        if (world.Career?.OralHistory?.Exists(p=>p.Edition==OralEdition.DerbyCaptions)==true) return DerbyCaptionsVersion;
        if (world.Career?.OralHistory?.Exists(p=>p.Edition==OralEdition.RotationCard)==true) return RotationCardVersion;
        if (world.CircuitOrigin?.Key==LeagueCalendar.Mesaoria) return MesaoriaVersion;
        if (world.TwinEditions.Exists(i=>i.Home.Reservation!=null || i.Guest.Reservation!=null)) return AwayBylineVersion;
        if (world.StandDebates.Exists(d=>d.Entries.Any(e=>e.Reply==StandReply.Drive))) return JointDriveVersion;
        if (world.TwinEditions.Exists(i=>i.Origins!=null)) return EditionNetworkVersion;
        if (world.TwinEditions.Count>0) return TwinEditionVersion;
        if (world.Career?.OralHistory?.Exists(p=>p.Bilingual(world))==true) return BilingualProofVersion;
        if (world.Career?.OralHistory?.Exists(p=>OralLeaf.Local(p.Edition))==true) return CommunityPrintVersion;
        if (world.Career?.OralHistory?.Exists(p=>p.Edition==OralEdition.Parallel)==true) return ParallelTextVersion;
        if (world.Career?.WitnessPages is {Count:>0}) return WitnessPageVersion;
        if (world.Career?.ContactRepairs is {Count:>0}) return RepairVersion;
        if (world.Career?.LettersHome is {Count:>0}) return PersonalLetterVersion;
        if (world.Career?.ParcelLoss!=null) return ParcelNoticeVersion;
        if (world.Career?.Commitments.Any(c=>c.Kind==CareerCommitmentKind.Mentor && c.Subject!=null)==true) return PortfolioLessonVersion;
        if (world.Career?.OfficeChoices is {Count:>0}) return OfficePreferenceVersion;
        if (world.Career?.Postings is {Count:>0}) return CivilPostingVersion;
        if (world.Career?.OralHistory is {Count:>0}) return OralHistoryVersion;
        if (world.Imprints.Any(v=>FleetbogenPress.Participates(world,v.Owner))) return FleetbogenVersion;
        if (world.Imprints.Count!=0) return ImprintVersion;
        if (world.ArchiveLetters.Count!=0) return ArchiveLetterVersion;
        if (world.StandMinutes.Count!=0) return StandCompactVersion;
        if (world.Career?.HasMatchbook == true) return MatchbookVersion;
        if (world.ArchiveRequest!=null) return ReaderVersion;
        if (world.MillhavenLetters.Count!=0) return MillhavenVersion;
        if (world.Homecoming!=null) return ReturnVersion;
        if (world.Interruption!=null) return InterruptedVersion;
        if (world.Career?.National!=null) return NationalFollowingVersion;
        if (world.Career?.Port!=null) return LoyaltyVersion;
        if (world.PortRegistrations.Count>0) return CharterVersion;
        if (world.NorthportLease!=null) return LeaseReviewVersion;
        if (world.Career?.Press?.Film!=null) return FilmVersion;
        if (world.Career?.Press?.Reports.Any(r=>r.Post?.Reply?.Question!=null)==true) return QuestionVersion;
        if (world.Career?.Press?.Reports.Any(r=>r.Circle!=null)==true) return StandCopyVersion;
        if (world.Career?.Responses?.Any(r=>r.Reaction!=null)==true) return ReaderReactionVersion;
        if (world.Career?.Portfolio!=null) return PortfolioVersion;
        if (world.Career?.FeaturedColumn!=null) return FeaturedColumnVersion;
        if (world.Career?.Responses!=null || world.Career?.MutedReaders!=null) return ReaderResponseVersion;
        if (world.ClubTransitions.Any(t=>t.Federation?.Gate!=null)) return GateContributionVersion;
        if (world.Career?.Continuity!=null) return ContinuityVersion;
        if (world.SectionsPausedOn!=null) return SocietyPauseVersion;
        if (world.RestrictedFunds.Any(f=>f.Movements.Any(m=>
            m.ExpenseId?.StartsWith(MatchGrant.Prefix,StringComparison.Ordinal)==true))) return MatchGrantVersion;
        if (world.Harbour != null) return HarbourVersion;
        if (world.PolicyDisputes.Any(TerraceMandate.IsPolicy)) return TerraceMandateVersion;
        if (world.StandBreaks.Count>0) return StandReliefVersion;
        if (world.StandDebates.Count>0) return StandDebateVersion;
        if (world.Pantry != null) return PantryVersion;
        if (world.PrintLessons.Count > 0) return PrintLessonsVersion;
        if (world.PrintStay != null) return PrintStayVersion;
        if (world.Career?.Moves != null) return HouseholdMoveVersion;
        if (world.History.Any(h=>DepotPlacement.IsRecord(h.Type))) return DepotPlacementVersion;
        if (world.History.Any(h=>IndependentRole.IsRecord(h.Type))) return IndependentRoleVersion;
        if (world.Career?.Origin != null) return OriginVersion;
        if (world.Career?.Conversations != null) return ConversationVersion;
        if (world.Career?.OtherClubs != null) return FollowingVersion;
        if (world.NorthRoom != null) return RoomVersion;
        if (world.ClubTrust != null) return TrustVersion;
        if (world.Career?.ShirtTransfers != null) return ResaleVersion;
        if (world.CoastAgreements.Count != 0) return CoastVersion;
        if (UsesTypefaces(world)) return TypefaceVersion;
        if (world.OldEnd != null) return GroundTransferVersion;
        if (world.CivicLife.Count != 0) return CivicLifeVersion;
        if (world.Career?.ShirtSlips != null) return ShirtFormatVersion;
        if (world.MotifReviews.Count > 0) return MotifVersion;
        if (world.History.Any(h => LifeChapter.IsRecord(h.Type))) return LifeChapterVersion;
        if (world.SectionPrints.Count > 0) return SectionPrintVersion;
        if (world.Career?.SectionFriends != null) return SectionContactVersion;
        if (world.Career?.SectionPasses is { Count: > 0 }) return SocietyVersion;
        if (world.TriggeredEvents.Any(e => StandHandover.Applies(e.DefinitionId))) return HandoverFormatVersion;
        if (world.Career?.SportingMemories != null) return SportingMemoryVersion;
        if (world.Career?.Press?.Publication?.Any(e=>e.Cover!=null)==true) return JointCoverFormatVersion;
        if (world.Career?.AwayShifts().Any() == true) return AwayShiftFormatVersion;
        if (UsesSymbols(world)) return SymbolFormatVersion;
        if (world.Sandbox != null) return SandboxFormatVersion;
        if (world.History.Any(h => h.Type == MatchChronicle.Link)) return MatchChronicleFormatVersion;
        if (world.Career?.Press?.Publication?.Any(e => e.Contract != null) == true) return PrintSupplierFormatVersion;
        if (world.Career?.DesignCommissions is { Count: > 0 }) return DesignCommissionFormatVersion;
        if (world.ClubTransitions.Any(t => t.Regional != null)) return RegionalReviewVersion;
        if (world.History.Any(h => HeadquartersCase.IsRecord(h.Type))) return HeadquartersCaseFormatVersion;
        if (world.Career?.Press?.Publication != null) return PublicationFormatVersion;
        if (world.Career?.TicketGifts != null) return TicketGiftFormatVersion;
        if (world.WorkshopProjects.Count != 0) return WorkshopProjectFormatVersion;
        if (world.Career?.Charity != null) return CharityFormatVersion;
        if (world.GoodsRuns.Count != 0) return GoodsFormatVersion;
        if (world.Career?.Descriptions != null) return SelfRecordVersion;
        if (world.Choreographies.Any(c => c.SecondSector != null)) return SecondSectorFormatVersion;
        if (world.OfficialLetters.Count > 0) return OfficialLettersFormatVersion;
        if (world.Career?.Sport != null) return CourtFormatVersion;
        if (world.Career?.Names != null) return NameplateVersion;
        if (world.Career?.Trips.Any(PersonalRefund.Closed) == true) return PersonalRefundFormatVersion;
        if (world.GuestSectors.Count > 0) return GuestAdmissionFormatVersion;
        if (world.StandDesigns.Any(d => d.Revisions.Any(r => r.Layers.Any(l => l.LocalMosaic != null)))) return LocalMosaicFormatVersion;
        if (world.LinkedCircuit != null) return LinkedFormatVersion;
        if (PersonalItinerary.HasReservations(world.Career)) return ItineraryFormatVersion;
        if (world.StandDesigns.Any(d => d.Revisions.Any(r => r.Layers.Any(l => l.LayerName != null)))) return LayerNameFormatVersion;
        if (world.Career?.AwayDays?.Any(d => d.Journey != null) == true) return CityReservationFormatVersion;
        if (world.Career?.CityVisits is { Count: > 0 }) return CityVisitFormatVersion;
        if (world.CircuitOrigin is { Key: not "terrace-circuits" }) return CountryFormatVersion;
        if (world.CircuitOrigin != null) return CircuitFormatVersion;
        if (world.Career?.Press != null) return PressFormatVersion;
        if (world.ClubTransitions.Any(t => t.AccessReviews != null)) return AccessPolicyFormatVersion;
        if (world.Choreographies.Any(c => c.Edition != null)) return EditionFormatVersion;
        if (world.Career?.Opening is not null) return OpeningFormatVersion;
        if (world.Career?.AwayDays is { Count: > 0 }) return AwayDayFormatVersion;
        if (world.Career?.Commitments.Any(c => c.Kind == CareerCommitmentKind.ShareHistory) == true) return VeteranStoryFormatVersion;
        if (world.PolicyDisputes.Any(q => q.Status == PolicyDisputeStatus.Lapsed)) return LapsedMotionFormatVersion;
        if (world.Career?.Commitments.Any(c => c.Kind == CareerCommitmentKind.MatchDebrief) == true) return MatchDebriefFormatVersion;
        if (world.Career?.Commitments.Any(c => c.Kind == CareerCommitmentKind.VouchForTrainee) == true) return SponsorshipFormatVersion;
        if (world.Career?.FirstHouseholdBill is not null) return HouseholdBudgetFormatVersion;
        if (world.Career?.WorkChanges is { Count: > 0 }) return WorkScheduleFormatVersion;
        if (world.Choreographies.Any(display => display.Cancellation is not null)) return ChoreographyCancellationFormatVersion;
        if (world.StandDesigns.SelectMany(design => design.Revisions).SelectMany(revision => revision.Layers)
                .Any(layer => layer.Mirrored)) return MirrorFormatVersion;
        if (world.StandDesigns.SelectMany(design => design.Revisions).SelectMany(revision => revision.Layers)
                .Any(layer => layer.LayerId.HasValue || layer.Hidden)) return LayerIdentityFormatVersion;
        if (world.Career?.Duties is { Count: > 0 }) return CareerDutyFormatVersion;
        if (SerrandiaPyramid.IsEnrolled(world)) return SerrandiaPyramidFormatVersion;
        if (world.Career?.Identity is not null || world.Career?.Keepsakes is { Count: > 0 }
            || world.FanzineIssues.Any(issue => issue.EditorId.HasValue)) return SupporterIdentityFormatVersion;
        if (world.Countries.Values.Any(country => country.SimulatedEconomy.HasValue)
                || world.History.Any(record => RequiresRegionalRules(record.Type))) return RegionalEconomyFormatVersion;
        if (world.StandDesigns.SelectMany(design => design.Revisions).SelectMany(revision => revision.Layers)
                .Any(layer => layer.QuarterTurns != 0 || layer.TransparencyPercent != 0)) return StandTransformFormatVersion;
        if (world.MatchdayPlans.Any(plan => plan.Cancellation is not null)) return AwayTravelCancellationFormatVersion;
        if (world.HeadquartersImprovements.Count > 0) return HeadquartersImprovementFormatVersion;
        if (world.Career?.Commitments.Any(item => item.Kind == CareerCommitmentKind.ReturnToActivity) == true) return CareerContinuationFormatVersion;
        if (world.Banners.Any(banner => banner.Restorations.Count > 0)) return BannerRestorationFormatVersion;
        if (world.HeadquartersDecisions.Count > 0) return HeadquartersFormatVersion;
        if (world.FanzineIssues.Count > 0) return FanzineFormatVersion;
        if (world.InternationalPrograms
            .GroupBy(program => (program.OrganizerId, program.Kind)).Any(group => group.Count() > 1)) return YearlyExchangeFormatVersion;
        return StandardFormatVersion;
    }

    /// <summary>Prepare this process's JSON contracts without a world, a path or a real write.</summary>
    public static void PrepareSerialization() => JsonSerializer.Serialize(Stream.Null, new CampaignSnapshot(), Options);

    /// <summary>Large campaigns can store the same snapshot inside a gzip stream.</summary>
    public void Save(WorldState world, string path, bool writeSummary = false, bool compress = false)
        => WriteSave(world, path, writeSummary, compress, null);

    private SlotEdition WriteSave(WorldState world, string path, bool writeSummary, bool compress, SlotEdition? source, bool manual = false, bool createOnly = false)
    {
        var snapshot = new CampaignSnapshot
        {
            Sandbox = world.Sandbox,
            CircuitOrigin = world.CircuitOrigin,
            LinkedCircuit = world.LinkedCircuit,
            GuestSectors = world.GuestSectors.Count == 0 ? null : world.GuestSectors.Values.OrderBy(p => p.Match.Value).ToList(),
            OfficialLetters = world.OfficialLetters.Count > 0 ? world.OfficialLetters : null,
            MotifReviews = world.MotifReviews.Count > 0 ? world.MotifReviews : null,
            SectionPrints = world.SectionPrints.Count > 0 ? world.SectionPrints : null,
            SeasonNotes = world.SeasonNotes.Count>0 ? world.SeasonNotes.ToList() : null,
            Opening = world.Opening,
            OldEnd = world.OldEnd,
            ClubTrust = world.ClubTrust,
            NorthportLease = world.NorthportLease,
            PortRegistrations = world.PortRegistrations.Count==0 ? null : world.PortRegistrations.ToArray(),
            NorthRoom = world.NorthRoom,
            Harbour = world.Harbour,
            PortDistricts = world.PortDistricts.Count==0 ? null : world.PortDistricts.ToArray(),
            SectionsPausedOn = world.SectionsPausedOn,
            Interruption = world.Interruption,
            Homecoming = world.Homecoming,
            NorthernFile = world.NorthernFile,
            Nations = world.Nations,
            MillhavenLetters = world.MillhavenLetters.Count==0 ? null : world.MillhavenLetters,
            ArchiveRequest = world.ArchiveRequest,
            ReadingDesk = world.ReadingDesk,
            VolunteerEvenings = world.VolunteerEvenings.Count == 0 ? null : world.VolunteerEvenings.ToList(),
            StandMinutes = world.StandMinutes.Count==0 ? null : world.StandMinutes.ToList(),
            ArchiveLetters = world.ArchiveLetters.Count==0 ? null : world.ArchiveLetters.ToList(),
            ArchiveVisits = world.ArchiveVisits.Count==0 ? null : world.ArchiveVisits.ToList(),
            Imprints = world.Imprints.Count==0 ? null : world.Imprints.ToList(),
            FormatVersion = RequiredFormat(world),
            CurrentDate = world.CurrentDate,
            HeadquartersDecisions = world.HeadquartersDecisions.Count == 0 ? null : world.HeadquartersDecisions.ToList(),
            HeadquartersCharges = world.HeadquartersCharges.Count == 0 ? null : world.HeadquartersCharges.ToList(),
            HeadquartersImprovements = world.HeadquartersImprovements.Count == 0 ? null : world.HeadquartersImprovements.ToList(),
            FanzineIssues = world.FanzineIssues.Count == 0 ? null : world.FanzineIssues.ToList(),
            Wire = world.Wire,
            GroupMarks = world.GroupMarks.Count == 0 ? null : world.GroupMarks.ToList(),
            WorkshopProjects = world.WorkshopProjects.Count == 0 ? null : world.WorkshopProjects.ToList(),
            GoodsRuns = world.GoodsRuns.Count == 0 ? null : world.GoodsRuns.ToList(),
            RandomSeed = world.RandomSeed,
            IdentifierSequence = world.IdentifierSequence,
            SelectedOrganizationId = world.SelectedOrganizationId?.Value,
            Countries = world.Countries.Values.Select(item => new CountrySnapshot(item.Id.Value, item.Name, item.Provenance, item.SimulatedEconomy)).ToList(),
            Cities = world.Cities.Values.Select(item => new CitySnapshot(item.Id.Value, item.CountryId.Value, item.Name, item.Provenance)).ToList(),
            Venues = world.Venues.Values.Select(item => new VenueSnapshot(item.Id.Value, item.CityId.Value, item.Name, item.Provenance)).ToList(),
            InternationalPrograms = world.InternationalPrograms.Select(ToInternationalSnapshot).ToList(),
            StandBreaks = world.StandBreaks.Count==0 ? null : world.StandBreaks,
            StandDebates = world.StandDebates.Count==0 ? null : world.StandDebates,
            Unions = world.Unions.Count==0 ? null : world.Unions,
            StandSchools = world.StandSchools.Count == 0 ? null : world.StandSchools,
            ProgrammeOrders = world.ProgrammeOrders.Count == 0 ? null : world.ProgrammeOrders,
            FoodCalls = world.FoodCalls.Count==0 ? null : world.FoodCalls,
            Pantry = world.Pantry,
            PrintLessons = world.PrintLessons.Count == 0 ? null : world.PrintLessons,
            PrintStay = world.PrintStay,
            GuestShows = world.GuestShows.Count == 0 ? null : world.GuestShows,
            HomeMandates = world.HomeMandates.Count>0 ? world.HomeMandates : null,
            LetterVotes = world.LetterVotes.Count>0 ? world.LetterVotes : null,
            TwinEditions = world.TwinEditions.Count>0 ? world.TwinEditions : null,
            CoastAgreements = world.CoastAgreements.Count == 0 ? null : world.CoastAgreements,
            CivicLife = world.CivicLife.Count == 0 ? null : world.CivicLife,
            ClubTransitions = world.ClubTransitions.Count == 0 ? null : world.ClubTransitions,
            EconomicCrises = world.EconomicCrises.Count == 0 ? null : world.EconomicCrises,
            PersonalCareer = world.Career,
            Clubs = world.Clubs.Values.Select(c => new ClubSnapshot(c.Id.Value, c.Name, c.City, c.Provenance, c.Ground, c.HomeVenueId?.Value)).ToList(),
            Organizations = world.Organizations.Values.Select(o => new OrganizationSnapshot(o.Id.Value, o.Name, o.ClubId.Value, o.Cash, o.Governance,
                o.Members.ToDictionary(m => m.Key.Value, m => m.Value), o.Principles.ToList(), o.LeaderId?.Value, o.LeadershipConfidence, o.Provenance,
                o.Locality, o.Seat)).ToList(),
            Characters = world.Characters.Values.Select(c => new CharacterSnapshot(c.Id.Value, c.Name, c.BirthDate, c.ClubAffinity.Value, c.Skills.ToList(), c.Provenance,
                c.Locality, c.SteppedBackOn)).ToList(),
            Fixtures = world.Fixtures.Select(f => new FixtureSnapshot(f.Id.Value, f.HomeClubId.Value, f.AwayClubId.Value, f.Date,
                f.Result is null ? null : new MatchResultSnapshot(f.Result.Value.HomeGoals, f.Result.Value.AwayGoals), f.Provenance, f.Kind, f.VenueId?.Value)).ToList(),
            Relationships = world.Relationships.Select(r => new RelationshipSnapshot(r.From.Value, r.To.Value, r.Trust, r.Affinity, r.IsKnown)).ToList(),
            Memories = world.Memories.Select(m => new MemorySnapshot(m.Id.Value, m.CharacterId.Value, m.Date, m.HistoricalEventId.Value,
                m.Summary, m.Significance, m.IsKnown)).ToList(),
            History = world.History.Select(h => new HistorySnapshot(h.Id.Value, h.Date, h.Type, h.Description,
                h.RelatedEntityIds.Select(id => id).ToList(), h.Provenance, h.RestrictedTo?.Select(id => id.Value).ToList(),h.Response)).ToList(),
            Transactions = world.Transactions.Select(t => new TransactionSnapshot(t.Id, t.Date, t.Amount, t.Source, t.Destination, t.Category)).ToList(),
            EventDefinitions = world.EventDefinitions.Values.Select(ToSnapshot).ToList(),
            TriggeredEvents = world.TriggeredEvents.Select(e => new TriggeredEventSnapshot(e.Id.Value, e.DefinitionId.Value, e.OrganizationId.Value,
                e.TriggeredOn, e.TriggeringHistoryId.Value, e.EligibleCharacters.Select(id => id.Value).ToList(),
                e.SelectedChoiceId, e.ResolvedOn, e.CounterpartOrganizationId?.Value)).ToList(),
            MatchdayPlans = world.MatchdayPlans.Select(ToPlanSnapshot).ToList(),
            Seasons = world.Seasons.Select(season => new SeasonSnapshot(season.Id.Value, season.CompetitionId.Value, season.CompetitionName,
                season.Name, season.Participants.Select(club => club.Value).ToList(), season.FixtureIds.Select(id => id.Value).ToList(),
                season.Provenance, season.CompletedOn, season.CompletionHistoryId?.Value)).ToList(),
            ChoreographyProposals = world.ChoreographyProposals.Select(p => new ChoreographyProposalSnapshot(p.Id.Value, p.FixtureId.Value,
                p.ProposerId.Value, p.PartnerId.Value, p.LayoutId, p.ProposerCost, p.PartnerCost, p.ProposedOn, p.Response, p.DeclineReason,
                p.HistoryId.Value,p.Reference)).ToList(),
            Choreographies = world.Choreographies.Select(c => new ChoreographySnapshot(c.Id.Value, c.OrganizationId.Value, c.FixtureId.Value,
                c.LayoutId, c.LayoutLabel, c.Pattern.ToList(), c.MinimumParticipants, c.Cost, c.ConfirmedOn, c.TransactionId,
                c.ConfirmationHistoryId.Value,
                c.Partner is not { } partner ? null
                    : new ChoreographyPartnerSnapshot(partner.OrganizationId.Value, partner.ProposalId.Value, partner.Cost, partner.TransactionId),
                c.Outcome is not { } outcome ? null
                    : new ChoreographyOutcomeSnapshot(outcome.ResolvedOn, outcome.Result,
                        outcome.OrganizerParticipants.Select(id => id.Value).ToList(), outcome.PartnerParticipants.Select(id => id.Value).ToList(),
                        outcome.HistoryId.Value, outcome.RelationshipHistoryId?.Value, outcome.Quality),
                c.Design is not { } terms ? null : new DesignTermsSnapshot(terms.DesignId.Value, terms.Revision, terms.SectorId,
                    terms.Capacity, terms.PreparationDays, terms.EstimatedQuality),
                c.Cancellation is not { } withdrawal ? null :
                    new ChoreographyCancellationSnapshot(withdrawal.CancelledOn, withdrawal.Reason, withdrawal.HistoryId.Value), c.Edition, c.SecondSector, c.FollowUp, c.ClubPayment)).ToList(),
            StandDesigns = world.StandDesigns.Select(ToDesignSnapshot).ToList(),
            Banners = world.Banners.Select(ToBannerSnapshot).ToList(),
            PassportStamps = world.PassportStamps.Select(ToPassportSnapshot).ToList(),
            ChantPlans = world.ChantPlans.Select(ToChantSnapshot).ToList(),
            CommunityEvents = world.CommunityEvents.Select(ToCommunitySnapshot).ToList(),
            Collectibles = world.Collectibles.Select(item => new CollectibleSnapshot(item.Id.Value, item.OwnerId.Value,
                item.SourceEventId.Value, item.AcquiredOn, item.Name, item.Description, item.HistoryId.Value, item.Provenance)).ToList(),
            PlayerTierEntries = world.PlayerTierEntries.Select(item => new PlayerTierSnapshot(item.OwnerId.Value, item.Kind,
                item.TargetId, item.Tier, item.LastChangedOn)).ToList(),
            OrganizationRelationships = world.OrganizationRelationships.Select(r => new OrganizationRelationshipSnapshot(r.From.Value, r.To.Value,
                r.Trust, r.Affinity, r.Reliability, r.LastChangedOn, r.LastHistoryId?.Value)).ToList(),
            RelationshipFacts = world.RelationshipFacts.Select(f => new RelationshipFactSnapshot(f.Id.Value, f.Kind, f.From.Value, f.To?.Value,
                f.Description, f.RecordedOn, f.Visibility, f.Amount, f.DueOn, f.Severity, f.SourceHistoryId?.Value, f.ResolvedOn, f.DefaultedOn,
                f.Provenance)).ToList(),
            HiddenMotives = world.HiddenMotives.Select(m => new HiddenMotiveSnapshot(m.Id.Value, m.HolderId.Value, m.OrganizationId.Value, m.Kind,
                m.PublicStance, m.PrivateReality, m.Since, m.EndedOn, m.Provenance)).ToList(),
            InformationLeads = world.InformationLeads.Select(l => new InformationLeadSnapshot(l.Id.Value, l.SubjectId.Value, l.Topic, l.Statement,
                l.Basis, l.BasisId, l.SourceId.Value, l.SourceChannel, l.SecondSourceId.Value, l.SecondSourceChannel, l.Order, l.ImpliedTrust,
                l.ImpliedReliability, l.ImpliedAffinity, l.Provenance)).ToList(),
            KnowledgeClaims = world.KnowledgeClaims.Select(c => new KnowledgeClaimSnapshot(c.Id.Value, c.ObserverId.Value, c.SubjectId.Value,
                c.LeadId.Value, c.Topic, c.Statement, c.LearnedOn, c.Status,
                c.Evidence.Select(e => new ClaimEvidenceSnapshot(e.On, e.Method, e.Finding, e.SourceId?.Value, e.Summary, e.HistoryId.Value)).ToList())).ToList(),
            SupporterBackgrounds = world.SupporterBackgrounds.Select(b => new SupporterBackgroundSnapshot(b.CharacterId.Value, b.Source, b.PublicRecord,
                b.StatedMotivation, b.Ties.Select(t => new BackgroundTieSnapshot(t.From.Value, t.To.Value, t.Trust, t.Affinity, t.IsKnown)).ToList(),
                b.Provenance)).ToList(),
            CharacterBeliefs = world.CharacterBeliefs.Select(b => new CharacterBeliefSnapshot(b.CharacterId.Value, b.Dimension, b.Value, b.IsDeclared,
                b.Provenance)).ToList(),
            MembershipCandidacies = world.MembershipCandidacies.Select(c => new CandidacySnapshot(c.Id.Value, c.OrganizationId.Value, c.CharacterId.Value,
                c.NominatedOn, c.NominationHistoryId.Value,
                c.Recommendation is { } given ? new RecommendationSnapshot(given.RecommenderId.Value, given.RecordedOn, given.HistoryId.Value) : null,
                c.Refusals.Select(r => new RecommendationSnapshot(r.MemberId.Value, r.On, r.HistoryId.Value)).ToList(),
                c.Waiver is { } waiver ? new RecommendationSnapshot(waiver.LeaderId.Value, waiver.On, waiver.HistoryId.Value) : null,
                c.Status, c.AdmittedBy, c.ResolvedOn, c.ResolutionHistoryId?.Value, c.NominatedByNpc, c.Article, c.Recommendation?.Home)).ToList(),
            PolicyDisputes = world.PolicyDisputes.Select(d => new PolicyDisputeSnapshot(d.Id.Value, d.OrganizationId.Value, d.PolicyId, d.Title, d.Dimension,
                d.ForWhenPositive, d.ForLabel, d.AgainstLabel, d.ForPrinciple, d.AgainstPrinciple, d.RaisedOn, d.RaisedHistoryId.Value,
                d.DeclaredStances.Select(s => new DeclaredStanceSnapshot(s.CharacterId.Value, s.Position, s.DeclaredOn)).ToList(),
                d.LastConsultedOn, d.Status, d.SettledPosition, d.SettledOn, d.SettledHistoryId?.Value){Petition=d.Petition}).ToList(),
            CharterMotions = world.CharterMotions.Count==0 ? null : world.CharterMotions,
            LeadershipDecisions = world.LeadershipDecisions.Select(d => new LeadershipDecisionSnapshot(d.Id.Value, d.OrganizationId.Value, d.OpenedOn, d.Cause,
                d.OpenedHistoryId.Value, d.IncumbentAtOpening?.Value, d.ChallengerId?.Value, d.DisputeId?.Value,
                d.FailedAttempts.Select(a => new LeadershipAttemptSnapshot(a.On, ToSnapshot(a.Terms), a.ConsentWeight, a.RequiredWeight, a.TotalWeight,
                    a.Withheld.Select(id => id.Value).ToList(), a.HistoryId.Value)).ToList(),
                d.Outcome is not { } o ? null
                    : new LeadershipOutcomeSnapshot(o.Kind, o.LeaderId.Value, o.Approach, o.Governance, o.Legitimacy,
                        o.Ballots.Select(b => new LeadershipBallotSnapshot(b.VoterId.Value, b.ChoiceId?.Value, b.Weight)).ToList(),
                        o.Terms is null ? null : ToSnapshot(o.Terms),
                        o.Disagreements.Select(x => new LeadershipDisagreementSnapshot(x.CharacterId.Value, x.Reason, x.Voiced)).ToList(),
                        o.ConcludedOn, o.HistoryId.Value, o.SuccessionHistoryId?.Value) { Election=o.Election })).ToList(),
            RegionalBranches = world.RegionalBranches.Select(b => new RegionalBranchSnapshot(b.Id.Value, b.ParentId.Value, b.BranchOrganizationId.Value,
                b.SiteId, b.Locality, b.Venue, b.FoundedOn, b.FoundingHistoryId.Value, b.Autonomy,
                b.AutonomyChanges.Select(c => new AutonomyChangeSnapshot(c.On, c.From, c.To, c.HistoryId.Value)).ToList(),
                b.Requests.Select(r => new RedesignationRequestSnapshot(r.On, r.FundId.Value, r.FromPurposeId, r.ToPurposeId, r.Granted, r.Consent, r.Required,
                    r.Withheld.Select(id => id.Value).ToList(), r.HistoryId.Value)).ToList(),
                b.FailedIndependence.Select(a => new IndependenceAttemptSnapshot(a.On, a.Settlement, a.LocalSupport, a.LocalRequired, a.HistoryId.Value)).ToList(),
                b.Split is not { } s ? null : new BranchSplitSnapshot(s.On, s.Kind, s.Settlement, s.FormerName, s.LocalSupport, s.LocalRequired, s.ParentConsent,
                    s.ParentRequired, s.SettledAmount, s.ObligationId?.Value, s.HistoryId.Value),
                b.Provenance)).ToList(),
            BranchFoundingAttempts = world.BranchFoundingAttempts.Select(a => new FoundingAttemptSnapshot(a.ParentId.Value, a.SiteId, a.LocalLeaderId.Value,
                a.Autonomy, a.On, a.Founders, a.FoundersRequired, a.Consent, a.Required, a.HistoryId.Value)).ToList(),
            RestrictedFunds = world.RestrictedFunds.Select(f => new RestrictedFundSnapshot(f.Id.Value, f.HolderId.Value, f.PurposeId, f.Source, f.GrantorId?.Value,
                f.CreatedOn, f.Movements.Select(m => new FundMovementSnapshot(m.On, m.Kind, m.Amount, m.Description, m.TransactionId, m.HistoryId.Value,
                    m.ExpenseId, m.FundingPurposeId)).ToList(),
                f.Redesignations.Select(r => new FundRedesignationSnapshot(r.On, r.FromPurposeId, r.ToPurposeId, r.HistoryId.Value)).ToList(), f.ClosedOn)).ToList(),
            ExpensePayments = world.ExpensePayments.Select(p => new ExpensePaymentSnapshot(p.OrganizationId.Value, p.ExpenseId, p.PaidOn, p.Amount, p.Source,
                p.FundId?.Value, p.OffPurpose, p.TransactionId, p.HistoryId.Value)).ToList(),
            FinancialReviews = world.FinancialReviews.Select(r => new FinancialReviewSnapshot(r.Id.Value, r.ReviewerId.Value, r.On, r.TreasurerId?.Value,
                r.Findings.Select(f => new ReviewFindingSnapshot(f.FundId.Value, f.HolderId.Value, f.TransactionId, f.Amount, f.Established)).ToList(),
                r.HistoryId.Value, r.Mandate)).ToList()
        };

        var target = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(target) ?? ".";
        Directory.CreateDirectory(directory);
        // Stage in the destination directory so a failed write cannot truncate the last valid campaign.
        var temporary = Path.Combine(directory, $".terrace-save-{Guid.NewGuid():N}.tmp");
        var stagingCreated = false;
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stagingCreated = true;
                if (compress)
                {
                    using var compressed = new GZipStream(stream, CompressionLevel.Fastest, leaveOpen: true);
                    JsonSerializer.Serialize(compressed, snapshot, Options);
                }
                else
                    JsonSerializer.Serialize(stream, snapshot, Options);
                stream.Flush(flushToDisk: true);
            }
            var stamp = writeSummary ? new FileInfo(temporary) : null;
            var length = stamp?.Length ?? 0;
            var lastWriteTicks = stamp?.LastWriteTimeUtc.Ticks ?? 0;
            // The staged bytes have already been flushed. Check for an intervening save
            // before publishing. Retain the exact previous bytes on a format transition.
            var digest = manual ? CheckManualWrite(temporary, length, target, source) : null;
            if (createOnly)
            {
                if (HasCheckpoint(target) || File.Exists(CheckpointPath(target, FormatCopy)))
                    throw new SlotChangedException();
                // Another window may have filled the offered slot while the player
                // was deciding. Never replace that campaign or its rollback copy.
                File.Move(temporary, target, overwrite: false);
            }
            else if (source != null && snapshot.FormatVersion != source.Format)
            {
                var old = CheckpointPath(target, FormatCopy);
                File.Replace(temporary, target, old);
                if (source.Preview != null) TryWriteSummary(old, source.Bytes, source.Modified, source.Preview);
            }
            else if (OperatingSystem.IsWindows() && File.Exists(target))
                File.Replace(temporary, target, null);
            else
                File.Move(temporary, target, overwrite: true);
            var preview = writeSummary ? DescribeSlot(world, snapshot.FormatVersion, includeFixture: true) : null;
            if (preview != null) TryWriteSummary(target, length, lastWriteTicks, preview);
            return new SlotEdition(target, length, lastWriteTicks, snapshot.FormatVersion) { Preview = preview, ContentDigest = digest };
        }
        catch
        {
            try { if (stagingCreated) File.Delete(temporary); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Preserve the original save error if the staging file is inaccessible.
            }
            throw;
        }
    }

    public WorldState Load(string path) => Load(path, out _);

    /// <summary>
    /// The validation and materialization phase of a load: every record is checked and the world is built, or the whole load is
    /// rejected. Reading, decompression and phase timing are in JsonCampaignStore.LoadPerformance.cs.
    /// </summary>
    private WorldState Materialize(CampaignSnapshot snapshot)
    {
        if (snapshot.FormatVersion is < 1 or > CurrentFormatVersion)
            throw new InvalidDataException($"Unsupported campaign format version: {snapshot.FormatVersion}");

        ValidateRequiredRecords(snapshot.Clubs, nameof(snapshot.Clubs));
        ValidateRequiredRecords(snapshot.Characters, nameof(snapshot.Characters));
        ValidateRequiredRecords(snapshot.Organizations, nameof(snapshot.Organizations));
        ValidateRequiredRecords(snapshot.Fixtures, nameof(snapshot.Fixtures));
        ValidateRequiredRecords(snapshot.Relationships, nameof(snapshot.Relationships));
        ValidateRequiredRecords(snapshot.Memories, nameof(snapshot.Memories));
        ValidateRequiredRecords(snapshot.History, nameof(snapshot.History));
        ValidateRequiredRecords(snapshot.Transactions, nameof(snapshot.Transactions));
        ValidateRequiredRecords(snapshot.EventDefinitions, nameof(snapshot.EventDefinitions));
        ValidateRequiredRecords(snapshot.TriggeredEvents, nameof(snapshot.TriggeredEvents));
        ValidateEntityIds(snapshot.Clubs, item => item.Id, "club");
        ValidateEntityIds(snapshot.Characters, item => item.Id, "character");
        ValidateEntityIds(snapshot.Fixtures, item => item.Id, "fixture");
        if (snapshot.IdentifierSequence is < 0)
            throw new InvalidDataException("The campaign identifier sequence is negative.");

        var diagnostics = System.Environment.GetEnvironmentVariable("TERRACE_VALIDATION_TIMINGS") == "1"
            ? System.Diagnostics.Stopwatch.StartNew() : null;
        void RecordPhase(string phase)
        {
            if (diagnostics is null) return;
            Console.Error.WriteLine(FormattableString.Invariant($"VALIDATE {phase} {diagnostics.Elapsed.TotalMilliseconds:F2} ms"));
            diagnostics.Restart();
        }
        var world = new WorldState(snapshot.CurrentDate, snapshot.RandomSeed);
        world.RestoreIdentifierSequence(snapshot.IdentifierSequence ?? 0);
        LoadGeography(snapshot, world);
        world.Opening = snapshot.Opening;
        world.OldEnd = snapshot.OldEnd;
        foreach (var club in snapshot.Clubs)
        {
            if (club.HomeVenueId is { } ground && !world.Venues.ContainsKey(new VenueId(ground)))
                throw BrokenLink(CampaignReference.Venue,$"Club {club.Id} has an unknown home venue.");
            world.Clubs[new ClubId(club.Id)] = new FootballClub(new ClubId(club.Id), club.Name, club.City)
            {
                Provenance = club.Provenance ?? DataProvenance.Unverified,
                Ground = club.Ground,
                HomeVenueId = club.HomeVenueId is { } venue ? new VenueId(venue) : null
            };
        }
        foreach (var character in snapshot.Characters)
            world.Characters[new CharacterId(character.Id)] = new Character(new CharacterId(character.Id), character.Name, character.BirthDate, new ClubId(character.ClubAffinityId))
            {
                Skills = character.Skills?.ToHashSet() ?? new(),
                Provenance = character.Provenance ?? DataProvenance.Unverified,
                Locality = character.Locality,
                SteppedBackOn = character.SteppedBackOn
            };
        foreach (var organization in snapshot.Organizations)
        {
            var restored = new Organization(new OrganizationId(organization.Id), organization.Name, new ClubId(organization.ClubId), organization.Cash, organization.Governance)
            {
                Principles = organization.Principles ?? new(),
                LeaderId = organization.LeaderId is { } leaderId ? new CharacterId(leaderId) : null,
                LeadershipConfidence = organization.LeadershipConfidence ?? 100,
                Provenance = organization.Provenance ?? DataProvenance.Unverified,
                Locality = organization.Locality,
                Seat = organization.Seat
            };
            if (organization.Members is null)
                throw new InvalidDataException($"Organization {organization.Id} has a null member list.");
            foreach (var member in organization.Members)
            {
                var memberId = new CharacterId(member.Key);
                if (!world.Characters.ContainsKey(memberId))
                    throw new InvalidDataException($"Organization {organization.Id} has an unknown member {member.Key}.");
                restored.Members.Add(memberId, member.Value);
            }
            if (!world.Organizations.TryAdd(restored.Id, restored))
                throw new InvalidDataException($"Duplicate organization {organization.Id}.");
        }
        if (snapshot.SelectedOrganizationId is { } selectedOrganizationId)
        {
            var selected = new OrganizationId(selectedOrganizationId);
            if (!world.Organizations.ContainsKey(selected))
                throw new InvalidDataException($"Selected organization {selectedOrganizationId} does not exist.");
            world.SelectOrganization(selected);
        }
        foreach (var fixture in snapshot.Fixtures)
        {
            if (!Enum.IsDefined(fixture.Kind) || (fixture.VenueId is { } venue && !world.Venues.ContainsKey(new VenueId(venue))))
                throw BrokenLink(CampaignReference.Venue,$"Fixture {fixture.Id} has an unknown kind or venue.");
            (int HomeGoals, int AwayGoals)? result = fixture.Result is null
                ? null
                : (fixture.Result.HomeGoals, fixture.Result.AwayGoals);
            world.Fixtures.Add(new Fixture(new FixtureId(fixture.Id), new ClubId(fixture.HomeClubId), new ClubId(fixture.AwayClubId), fixture.Date)
            {
                Result = result,
                Provenance = fixture.Provenance ?? DataProvenance.Unverified,
                Kind = fixture.Kind,
                VenueId = fixture.VenueId is { } ground ? new VenueId(ground) : null
            });
        }
        foreach (var relationship in snapshot.Relationships)
            world.Relationships.Add(new Relationship(new CharacterId(relationship.From), new CharacterId(relationship.To), relationship.Trust, relationship.Affinity, relationship.IsKnown));
        foreach (var memory in snapshot.Memories)
            world.Memories.Add(new PersonalMemory(new MemoryId(memory.Id), new CharacterId(memory.CharacterId), memory.Date,
                new EventId(memory.HistoricalEventId), memory.Summary, memory.Significance, memory.IsKnown));
        foreach (var history in snapshot.History)
            world.History.Add(new HistoricalEvent(new EventId(history.Id), history.Date, history.Type, history.Description, history.RelatedEntityIds)
            {
                Provenance = history.Provenance ?? DataProvenance.Simulated,
                RestrictedTo = history.RestrictedTo?.Select(id => new OrganizationId(id)).ToArray(),
                Response=history.Response
            });
        foreach (var transaction in snapshot.Transactions)
            world.Transactions.Add(new FinancialTransaction(transaction.Id, transaction.Date, transaction.Amount, transaction.Source, transaction.Destination, transaction.Category));
        foreach (var definition in snapshot.EventDefinitions)
        {
            if (string.IsNullOrWhiteSpace(definition.Id) || !Enum.IsDefined(definition.Trigger)
                || !Enum.IsDefined(definition.Eligibility) || definition.Choices == null
                || definition.Choices.Any(c => c?.Effects == null || c.Effects.Any(e => e == null || !Enum.IsDefined(e.Kind)))
                || !world.EventDefinitions.TryAdd(new EventDefinitionId(definition.Id), FromSnapshot(definition)))
                throw new InvalidDataException("A saved event definition is invalid or duplicated.");
        }
        foreach (var triggeredEvent in snapshot.TriggeredEvents)
        {
            OrganizationId? counterpart = triggeredEvent.CounterpartOrganizationId is { } counterpartId ? new OrganizationId(counterpartId) : null;
            if (counterpart is { } other && (other.Value == triggeredEvent.OrganizationId || !world.Organizations.ContainsKey(other)))
                throw new InvalidDataException($"Triggered event {triggeredEvent.Id} names a missing counterpart or its own organization.");
            world.TriggeredEvents.Add(new TriggeredEvent(new TriggeredEventId(triggeredEvent.Id),
                new EventDefinitionId(triggeredEvent.DefinitionId), new OrganizationId(triggeredEvent.OrganizationId), triggeredEvent.TriggeredOn,
                new EventId(triggeredEvent.TriggeringHistoryId), triggeredEvent.EligibleCharacterIds.Select(id => new CharacterId(id)).ToList(),
                triggeredEvent.SelectedChoiceId, triggeredEvent.ResolvedOn)
            {
                CounterpartOrganizationId = counterpart
            });
        }
        RecordPhase("foundation");
        foreach (var plan in snapshot.MatchdayPlans ?? new())
            world.MatchdayPlans.Add(FromPlanSnapshot(plan, world, snapshot.FormatVersion));
        ValidateAwayTravelCancellations(world);
        RecordPhase("matchday");
        // The tournament determines whether a third-country follower can
        // travel to the second game. Validate the complete draw below.
        world.NorthernFile=snapshot.NorthernFile;
        world.Nations=snapshot.Nations;
        LoadPersonalCareer(snapshot, world);
        RecordPhase("personal");
        LoadTerraceCulture(snapshot, world);
        ValidatePersonalAttendance(world);
        // Only a locally authored gate needs the season membership and venue
        // register before replaying the guest queue. Leave other formats alone.
        var hasLocalGates=snapshot.Sandbox?.Countries?.Any(c=>c?.Ends?.Any(e=>e?.Allocation!=null)==true)==true;
        if ((hasLocalGates ? snapshot.FormatVersion<LocalAllocationVersion : snapshot.FormatVersion==LocalAllocationVersion)
            || !hasLocalGates && world.History.Any(h=>h.Type==LocalAllocation.HistoryType))
            throw new InvalidDataException("Missing local ticket terms or incompatible version.");
        if (!hasLocalGates) LoadGuestSectors(snapshot, world);
        ValidatePress(world, snapshot.FormatVersion);
        ValidateResponses(world, snapshot.FormatVersion);
        ValidateFeaturedColumn(world, snapshot.FormatVersion);
        RecordPhase("culture");
        LoadChantPlans(snapshot, world);
        if (snapshot.FormatVersion < 4 && snapshot.Seasons is { Count: > 0 })
            throw new InvalidDataException($"Format version {snapshot.FormatVersion} cannot contain league seasons.");
        RecordPhase("chants");
        try
        {
            world.AddSeasons((snapshot.Seasons ?? []).Select(season =>
                new LeagueSeason(new SeasonId(season.Id), new CompetitionId(season.CompetitionId), season.CompetitionName,
                    season.Name, season.ParticipantClubIds.Select(id => new ClubId(id)).ToList(),
                    season.FixtureIds.Select(id => new FixtureId(id)).ToList())
                {
                    Provenance = season.Provenance ?? DataProvenance.Unverified,
                    CompletedOn = season.CompletedOn,
                    CompletionHistoryId = season.CompletionHistoryId is { } historyId ? new EventId(historyId) : null
                }).ToList());
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidDataException($"Invalid season calendar: {exception.Message}", exception);
        }
        if (snapshot.FormatVersion < 5 && (snapshot.Choreographies is { Count: > 0 } || snapshot.ChoreographyProposals is { Count: > 0 }
                || snapshot.OrganizationRelationships is { Count: > 0 }))
            throw new InvalidDataException(
                $"Format version {snapshot.FormatVersion} cannot contain choreographies, proposals, or organization relationships.");
        if (hasLocalGates)
        {
            if(snapshot.CircuitOrigin!=null || snapshot.LinkedCircuit!=null)
                throw new InvalidDataException("Conflicting local and circuit origins.");
            world.BindSandbox(snapshot.Sandbox!);
            LoadGuestSectors(snapshot,world);
            // Every away purchase in an opted-in league began with inventory.
            // Legacy games can have earlier bookings without an order.
            var booked=world.MatchdayPlans.Where(p=>p.Venue==MatchdayVenue.Away).Select(p=>p.FixtureId)
                .Concat((world.Career?.Trips??[]).Where(t=>t.Venue==MatchdayVenue.Away).Select(t=>t.FixtureId));
            var matches=IndexFor(world).Fixtures;
            foreach(var id in booked.Distinct())
                if(!world.GuestSectors.ContainsKey(id) && matches[id] is [var match] && world.LocalGate(match)!=null)
                    throw new InvalidDataException("A local away purchase is missing its visitor inventory.");
        }
        RecordPhase("seasons");
        foreach (var proposal in snapshot.ChoreographyProposals ?? new())
            world.ChoreographyProposals.Add(FromProposalSnapshot(proposal, world));
        foreach (var choreography in snapshot.Choreographies ?? new())
            world.Choreographies.Add(FromChoreographySnapshot(choreography, world, snapshot.FormatVersion));
        ValidateChoreographyCancellations(world, snapshot.FormatVersion);
        ValidateFlagReferences(world,snapshot.FormatVersion);
        foreach (var relationship in snapshot.OrganizationRelationships ?? new())
            world.OrganizationRelationships.Add(FromOrganizationRelationshipSnapshot(relationship, world));

        // Older saves get no iceberg content: nothing is invented about what organizations privately know, want, or owe.
        if (snapshot.FormatVersion < 6 && (snapshot.RelationshipFacts is { Count: > 0 } || snapshot.HiddenMotives is { Count: > 0 }
                || snapshot.InformationLeads is { Count: > 0 } || snapshot.KnowledgeClaims is { Count: > 0 }))
            throw new InvalidDataException(
                $"Format version {snapshot.FormatVersion} cannot contain relationship facts, hidden motives, information leads, or knowledge claims.");
        RecordPhase("displays");
        foreach (var fact in snapshot.RelationshipFacts ?? new())
            world.RelationshipFacts.Add(FromFactSnapshot(fact, world));
        foreach (var motive in snapshot.HiddenMotives ?? new())
            world.HiddenMotives.Add(FromMotiveSnapshot(motive, world));
        foreach (var lead in snapshot.InformationLeads ?? new())
            world.InformationLeads.Add(FromLeadSnapshot(lead, world));
        foreach (var claim in snapshot.KnowledgeClaims ?? new())
            world.KnowledgeClaims.Add(FromClaimSnapshot(claim, world));

        // Older saves get no recruitment or governance content: no backgrounds, beliefs, bids, disputes, or decisions are invented.
        if (snapshot.FormatVersion < 7 && (snapshot.SupporterBackgrounds is { Count: > 0 } || snapshot.CharacterBeliefs is { Count: > 0 }
                || snapshot.MembershipCandidacies is { Count: > 0 } || snapshot.PolicyDisputes is { Count: > 0 }
                || snapshot.LeadershipDecisions is { Count: > 0 }))
            throw new InvalidDataException(
                $"Format version {snapshot.FormatVersion} cannot contain supporter backgrounds, beliefs, candidacies, policy disputes, or leadership decisions.");
        foreach (var background in snapshot.SupporterBackgrounds ?? new())
            world.SupporterBackgrounds.Add(FromBackgroundSnapshot(background, world));
        foreach (var belief in snapshot.CharacterBeliefs ?? new())
            world.CharacterBeliefs.Add(FromBeliefSnapshot(belief, world));
        foreach (var candidacy in snapshot.MembershipCandidacies ?? new())
            world.MembershipCandidacies.Add(FromCandidacySnapshot(candidacy, world));
        foreach (var dispute in snapshot.PolicyDisputes ?? new())
            world.PolicyDisputes.Add(FromDisputeSnapshot(dispute, world, snapshot.FormatVersion));
        foreach (var decision in snapshot.LeadershipDecisions ?? new())
            world.LeadershipDecisions.Add(FromDecisionSnapshot(decision, world));

        // Older saves get no branches or restricted money: nothing is invented about where groups meet or what they owe each other.
        if (snapshot.FormatVersion < 8 && (snapshot.RegionalBranches is { Count: > 0 } || snapshot.BranchFoundingAttempts is { Count: > 0 }
                || snapshot.RestrictedFunds is { Count: > 0 } || snapshot.ExpensePayments is { Count: > 0 } || snapshot.FinancialReviews is { Count: > 0 }))
            throw new InvalidDataException(
                $"Format version {snapshot.FormatVersion} cannot contain regional branches, restricted funds, expense payments, or financial reviews.");
        RecordPhase("social");
        foreach (var branch in snapshot.RegionalBranches ?? new())
            world.RegionalBranches.Add(FromBranchSnapshot(branch, world));
        foreach (var attempt in snapshot.BranchFoundingAttempts ?? new())
        {
            if (!world.Organizations.ContainsKey(new OrganizationId(attempt.ParentId)) || !world.Characters.ContainsKey(new CharacterId(attempt.LocalLeaderId))
                || !Enum.IsDefined(attempt.Autonomy) || string.IsNullOrWhiteSpace(attempt.SiteId))
                throw new InvalidDataException($"A branch founding attempt of organization {attempt.ParentId} refers to a missing organization or leader, or is incomplete.");
            world.BranchFoundingAttempts.Add(new BranchFoundingAttempt(new OrganizationId(attempt.ParentId), attempt.SiteId, new CharacterId(attempt.LocalLeaderId),
                attempt.Autonomy, attempt.On, attempt.Founders, attempt.FoundersRequired, attempt.Consent, attempt.Required, new EventId(attempt.HistoryId)));
        }
        foreach (var fund in snapshot.RestrictedFunds ?? new())
            world.RestrictedFunds.Add(FromFundSnapshot(fund, world));
        foreach (var payment in snapshot.ExpensePayments ?? new())
            world.ExpensePayments.Add(FromPaymentSnapshot(payment, world));
        foreach (var review in snapshot.FinancialReviews ?? new())
            world.FinancialReviews.Add(FromReviewSnapshot(review, world));
        RecordPhase("branches");
        LoadCommunityState(snapshot, world);
        ValidateTraditionProjects(world);
        ValidateStandReturns(world);
        RecordPhase("community");
        LoadFanzines(snapshot, world);
        ValidateGroupService(world,snapshot.FormatVersion);
        ValidateHandover(snapshot.FormatVersion,world);
        ValidateIndependentRoles(world,snapshot.FormatVersion);
        ValidatePracticeAdvice(world,snapshot.FormatVersion);
        LoadHeadquarters(snapshot, world);
        LoadInternationalPrograms(snapshot, world);
        LoadHarbourLease(snapshot,world);
        CheckLinks(CampaignReference.Association,()=>LoadPortRegistrations(snapshot,world));
        ValidatePortReview(world,snapshot.FormatVersion);
        LoadCivicLife(snapshot,world);
        LoadHarbourReturn(snapshot,world);
        LoadCoasts(snapshot,world);
        ValidateFestivalPledges(world,snapshot.FormatVersion);
        ValidatePrintLetters(world,snapshot.FormatVersion);
        ValidateFestivals(world,snapshot.FormatVersion);
        LoadInterruptedSeason(snapshot,world);
        LoadMillhaven(snapshot,world);
        LoadMillhavenArchive(snapshot,world);
        LoadDesk(snapshot,world);
        ValidateArchiveCustody(world);
        LoadPrintStay(snapshot,world);
        LoadPrintLessons(snapshot,world);
        LoadClubInstitutions(snapshot, world);
        RestoreTrust(world,snapshot);
        ValidateGateContributions(world,snapshot.FormatVersion);
        RestoreReadingRoom(world,snapshot);
        ValidateAccessPolicy(world, snapshot.FormatVersion);
        ValidateStandEditions(world, snapshot.FormatVersion);
        ValidateClubMaterials(world, snapshot.FormatVersion);
        ValidateSecondSectors(world, snapshot.FormatVersion);
        LoadGroupMarks(snapshot, world);
        LoadGoodsRuns(snapshot, world);
        LoadWorkshopProjects(snapshot, world);
        ValidateDesignCommissions(snapshot, world);
        LoadGuestShows(snapshot, world);
        RecordPhase("institutions");
        ValidateCareerProgression(snapshot, world);
        ValidateVeteranStories(snapshot, world);
        ValidateArchiveReturns(world);
        ValidateCareerDuties(snapshot, world);
        ValidateGuestConversations(world);
        ValidateCityVisits(world,snapshot.FormatVersion);
        ValidateLinings(world,snapshot.FormatVersion);
        RecordPhase("career");
        LoadRegionalEconomy(snapshot, world);
        ValidateConsignments(snapshot.FormatVersion,world);
        ValidateVolunteerCopies(snapshot.FormatVersion,world);
        ValidateMemberReservations(snapshot.FormatVersion,world);
        ValidateDepotPlacement(world,snapshot.FormatVersion);
        ValidateCivicSignals(world);
        ValidateGateReadings(world,snapshot.FormatVersion);
        ValidateFilm(world,snapshot.FormatVersion);
        ValidatePictureLoans(world);
        ValidateQuestions(world, snapshot.FormatVersion);
        ValidateIndependentPrinting(world, snapshot.FormatVersion);
        ValidatePortfolio(world, snapshot.FormatVersion);
        ValidatePersonalPayroll(snapshot, world);
        ValidateParcelNotice(world,snapshot.FormatVersion);
        ValidatePersonalHousehold(snapshot, world);
        CheckLinks(CampaignReference.Residence,()=>ValidateHouseholdMoves(world,snapshot.FormatVersion));
        LoadPantry(snapshot,world);
        LoadStandDebates(snapshot,world);
        LoadStandRelief(snapshot,world);
        // Both the original private volunteer activity and the signed posting
        // have been verified at this point. Link the two on the date of hire.
        var swaps=world.Career?.Postings?.Where(p=>p.CoverProof!=null).ToArray() ?? [];
        if(swaps.Length==0 && snapshot.FormatVersion==WorkshopRotaVersion ||
            swaps.Length>0 && snapshot.FormatVersion<WorkshopRotaVersion ||
            swaps.Any(p=>p.RotaReference(world)!=p.CoverProof))
            throw new InvalidDataException("A combined shift requires a recent workshop cover in the signed portfolio.");
        ValidateMemberContributions(world);
        ValidateAwayDays(snapshot, world);
        CheckLinks(CampaignReference.PersonalRecord,()=>ValidateSelfRecords(world, snapshot.FormatVersion));
        ValidateClubOrigin(world,snapshot.FormatVersion);
        ValidateContinuity(world,snapshot.FormatVersion);
        ValidatePortLoyalty(world,snapshot.FormatVersion);
        CheckLinks(CampaignReference.Association,()=>ValidateNorthernFile(world,snapshot.FormatVersion));
        CheckLinks(CampaignReference.Competition,()=>ValidateNationsCup(world,snapshot.FormatVersion));
        ValidateNationalFollowing(world,snapshot.FormatVersion);
        ValidateFollowing(world,snapshot.FormatVersion);
        ValidateClubConversations(world,snapshot.FormatVersion);
        ValidateClubLetters(world,snapshot.FormatVersion);
        ValidatePersonalItineraries(snapshot, world);
        ValidatePersonalRefunds(snapshot, world);
        ValidateSignatures(world, snapshot.FormatVersion);
        ValidateMatchbook(world, snapshot.FormatVersion);
        ValidateAmateurSport(world, snapshot.FormatVersion);
        ValidateTicketCharity(world, snapshot.FormatVersion);
        ValidateTicketGifts(world, snapshot.FormatVersion);
        ValidateShirtCounter(world, snapshot.FormatVersion);
        ValidateKitRoom(world, snapshot.FormatVersion);
        ValidateResales(world, snapshot.FormatVersion);
        ValidateProgrammes(world, snapshot.FormatVersion);
        ValidateInterestSessions(world, snapshot.FormatVersion);
        ValidateCareerPortraits(world,snapshot.FormatVersion);
        if (world.Career?.Sharing?.HasAffiliations==true
            ? snapshot.FormatVersion<AffiliationSharingVersion : snapshot.FormatVersion==AffiliationSharingVersion)
            throw new InvalidDataException("Profile visibility version mismatch.");
        if (world.Career?.Sharing is { } sharing
            ? snapshot.FormatVersion<SharingVersion || !sharing.ValidFor(world.Career)
            : snapshot.FormatVersion==SharingVersion)
            throw new InvalidDataException("A profile disclosure needs explicit, current particulars or work entries.");
        ValidateGroundTransfer(world,snapshot.FormatVersion);
        ValidateGateRefit(world,snapshot.FormatVersion);
        ValidateSeasonAlbums(world);
        ValidateHeadquartersCases(world, snapshot.FormatVersion);
        ValidateChapters(world,snapshot.FormatVersion);
        if (world.History.Any(h => MuseumWish.IsRecord(h.Type)))
        {
            var museumIndex = IndexFor(world);
            if (world.History.Any(h => MuseumWish.IsRecord(h.Type) && museumIndex.History[h.Id].Count != 1))
                throw new InvalidDataException("Duplicate museum wishlist record.");
            MuseumWish.Validate(world);
        }
        foreach (var branch in world.RegionalBranches)
            ValidateSplitObligation(branch, world);
        ValidateBranchRedress(world,snapshot.FormatVersion);
        if ((snapshot.FormatVersion == SerrandiaPyramidFormatVersion || world.Seasons.Any(season => season.CompetitionId == SerrandiaPyramid.Lower))
            && (snapshot.FormatVersion < SerrandiaPyramidFormatVersion || !SerrandiaPyramid.HasConsistentDivisions(world)))
            throw new InvalidDataException("A two-tier Serrandia calendar requires two distinct four-club divisions for every year and save format 27 or later.");
        ValidateRegionalContinuity(world, snapshot.FormatVersion);
        LoadUnions(snapshot.Unions,world,snapshot.FormatVersion);
        ValidateAssociationMinutes(world);
        ValidateSeasonOffice(world);
        ValidateTrialHosting(world, snapshot.FormatVersion);
        ValidateClubInvitations(world, snapshot.FormatVersion);
        ValidateNpcAwayShortages(world);
        ValidateTravelMandates(world);
        ValidateCommunityHosts(world,snapshot.FormatVersion);
        ValidateEventTeams(world,snapshot.FormatVersion);
        ValidateProgrammeReturns(world);
        var hasPyramid = world.Seasons.Any(s => s.CompetitionId.Value.ToString("D").StartsWith("77000000-0000-0008-",StringComparison.Ordinal));
        if (hasPyramid && snapshot.FormatVersion < CountryFormatVersion
            || !hasPyramid && snapshot.FormatVersion == CountryFormatVersion
            || hasPyramid != (snapshot.CircuitOrigin is { Key: not "terrace-circuits" })
            || (snapshot.FormatVersion == CircuitFormatVersion && snapshot.CircuitOrigin == null)
            || (snapshot.FormatVersion < CircuitFormatVersion && snapshot.CircuitOrigin != null))
            throw BrokenLink(CampaignReference.Association,"Invalid circuit origin for this format.");
        if (snapshot.FormatVersion == LocalMosaicFormatVersion && !world.StandDesigns.Any(d =>
            d.Revisions.Any(r => r.Layers.Any(l => l.LocalMosaic != null))))
            throw new InvalidDataException("A private mosaic save is missing its original masks.");
        if (snapshot.FormatVersion == LayerNameFormatVersion && !world.StandDesigns.Any(d =>
            d.Revisions.Any(r => r.Layers.Any(layer => layer.LayerName != null))))
            throw new InvalidDataException("A named-layer save is missing its labels.");
        if ((snapshot.LinkedCircuit != null && (snapshot.FormatVersion < LinkedFormatVersion || !hasPyramid))
            || (snapshot.FormatVersion == LinkedFormatVersion && snapshot.LinkedCircuit == null))
            throw BrokenLink(CampaignReference.Country,"Invalid companion country or format.");
        if (snapshot.CircuitOrigin != null) CheckLinks(CampaignReference.Association,()=>world.BindCircuit(snapshot.CircuitOrigin,snapshot.LinkedCircuit));
        ValidateCourtDates(world);
        ValidateAwayStays(world,snapshot.FormatVersion);
        ValidateRestPlans(world,snapshot.FormatVersion);
        // Local hall rules depend on the bound home and companion circuits.
        ValidateSociety(world,snapshot.FormatVersion);
        ValidateGuestEdition(world,snapshot.FormatVersion);
        ValidateSectionContacts(world,snapshot.FormatVersion);
        ValidateCityExchanges(world, snapshot.FormatVersion);
        ValidateSportingMemories(world,snapshot.FormatVersion);
        CheckRegionalTravel(snapshot.FormatVersion,world);
        ValidateHomeAppeals(world,snapshot.FormatVersion);
        ValidateAdmissionArticles(world, snapshot.FormatVersion);
        ValidateTrialMatches(world,snapshot.FormatVersion);
        ValidateCrossings(world,snapshot.FormatVersion);
        ValidateCoastTickets(world,snapshot.FormatVersion);
        ValidateInvitationShields(world,snapshot.FormatVersion);
        ValidateHomeBooks(world,snapshot.FormatVersion);
        ValidateBoycottReplies(world,snapshot.FormatVersion);
        ValidateWelcome(world,snapshot.FormatVersion);
        ValidateIntervals(world,snapshot.FormatVersion);
        ValidateMatchMemorySources(world,snapshot.FormatVersion);
        ValidateScarfUse(world,snapshot.FormatVersion);
        ValidateWharfPlan(world,snapshot.FormatVersion);
        ValidateOpening(world,snapshot.FormatVersion);
        ValidateMeetingResponses(world,snapshot.FormatVersion);
        ReadSeasonNotes(world,snapshot.FormatVersion,snapshot.SeasonNotes);
        ValidateFoodAppeals(world,snapshot.FormatVersion);
        LoadFoodCalls(snapshot,world);
        LoadStandSchools(snapshot, world);
        LoadProgrammeOrders(snapshot,world);
        ValidateOfficeHours(snapshot.FormatVersion, world);
        ValidateTravelShifts(world, snapshot.FormatVersion);
        ValidateHomeExchanges(world,snapshot.FormatVersion);
        ValidateStepFree(world,snapshot.FormatVersion);
        ValidateDisplayRevisions(world,snapshot.FormatVersion);
        RestoreStandMinutes(snapshot,world);
        RestoreArchiveLetters(snapshot,world);
        RestoreArchiveVisits(snapshot,world);
        RestoreImprints(snapshot,world);
        LoadTwinEditions(snapshot,world);
        LoadLetterVotes(snapshot,world);
        LoadHomeMandates(snapshot,world);
        ValidateOralHistory(world,snapshot.FormatVersion);
        ValidateOfficeAnswers(world,snapshot.FormatVersion);
        ValidatePortfolioLessons(world,snapshot.FormatVersion);
        ValidateEarnedPostings(world,snapshot.FormatVersion);
        ValidatePromisedAccounts(world,snapshot.FormatVersion);
        ValidateRepairs(world,snapshot.FormatVersion);
        ValidateWitnessPages(world,snapshot.FormatVersion);
        ValidateWitnessFolios(world,snapshot.FormatVersion);
        RestoreCharters(world,snapshot.FormatVersion,snapshot.CharterMotions);
        ValidateVacancyBallots(world);
        ValidateElectionSheets(world,snapshot.FormatVersion);
        ValidateCityOutings(world,snapshot.FormatVersion);
        ValidateRelief(world);
        if ((snapshot.Sandbox != null ? snapshot.FormatVersion < SandboxFormatVersion : snapshot.FormatVersion == SandboxFormatVersion) ||
            snapshot.Sandbox == null && world.Seasons.Any(SandboxCountry.IsLocal))
            throw new InvalidDataException("Missing local world or incompatible version.");
        if (snapshot.Sandbox != null && !hasLocalGates) world.BindSandbox(snapshot.Sandbox);
        var hasCharter = world.Sandbox?.Countries.Any(c => c.Ends.Any(t => t.Charter != null)) == true;
        if ((hasCharter ? snapshot.FormatVersion < LocalCharterVersion : snapshot.FormatVersion == LocalCharterVersion) ||
            (!hasCharter && world.History.Any(e => e.Type == LocalCharter.HistoryType)))
            throw new InvalidDataException("Missing founding register or incompatible format.");
        ValidateAnniversaries(world);
        ValidateStandInterviews(world);
        ValidateReaderCopies(world,snapshot.FormatVersion);
        ValidateStandReunions(world,snapshot.FormatVersion);
        ValidateIntroductions(world,snapshot.FormatVersion);
        ValidateDepartures(world,snapshot.FormatVersion);
        ValidateLeavingContacts(world,snapshot.FormatVersion);
        ValidateSupporterStart(world,snapshot.FormatVersion);
        ValidateReturnPartners(world,snapshot.FormatVersion);
        ValidateBranchPetitions(world,snapshot.FormatVersion);
        CheckLinks(CampaignReference.Symbol,()=>ValidateSymbols(world,snapshot.FormatVersion));
        if (UsesTypefaces(world) ? snapshot.FormatVersion < TypefaceVersion : snapshot.FormatVersion == TypefaceVersion)
            throw new InvalidDataException("Missing lettering style or incompatible format.");
        ValidateRegionalReviews(world, snapshot.FormatVersion);
        RestoreOfficialLetters(world,snapshot);
        RestoreSectionPrints(world,snapshot);
        ValidateTerraceMandates(world, snapshot);
        ValidatePetitions(world,snapshot.FormatVersion);
        RestoreMotifReviews(world,snapshot);
        ValidatePrintConcerns(world,snapshot.FormatVersion);
        RestoreHarbour(world,snapshot);
        RestoreDistricts(world,snapshot);
        ValidateMatchGrants(world,snapshot.FormatVersion);
        if (snapshot.FormatVersion<=SocietyPauseVersion && (snapshot.FormatVersion==SocietyPauseVersion)!=(snapshot.SectionsPausedOn!=null))
            throw new InvalidDataException("Section calendar option and save version disagree.");
        try { world.SetSectionPause(snapshot.SectionsPausedOn); }
        catch (InvalidOperationException e) { throw new InvalidDataException("Invalid section calendar date.",e); }
        if ((snapshot.Wire != null && snapshot.FormatVersion < WireVersion) ||
            (snapshot.Wire == null && snapshot.FormatVersion == WireVersion) ||
            (snapshot.Wire?.Staffed != null && snapshot.FormatVersion < NewsroomVersion) ||
            (snapshot.Wire?.Staffed == null && snapshot.FormatVersion == NewsroomVersion))
            throw new InvalidDataException("Pilot press and campaign save version disagree.");
        if (snapshot.Wire is { } wire) world.RestoreWire(wire);
        return world;
    }

    private static void ValidateEntityIds<T>(IEnumerable<T> rows, Func<T, Guid> identity, string kind)
    {
        var seen = new HashSet<Guid>();
        foreach (var row in rows)
        {
            var id = identity(row);
            if (id == Guid.Empty || !seen.Add(id)) throw new InvalidDataException($"Missing or duplicate {kind} ID {id}.");
        }
    }

    private static void ValidateRequiredRecords<T>(List<T>? records, string section) where T : class
    {
        if (records is null)
            throw new InvalidDataException($"Campaign section {section} is null.");
        if (records.Exists(static record => record is null))
            throw new InvalidDataException($"Campaign section {section} contains a null record.");
    }

    /// <summary>
    /// A saved branch link is rejected when it would duplicate a branch, attach one organization to two founders, make an organization
    /// its own branch, or change the club a branch supports: a branch and its founder always support the same club.
    /// </summary>
    private static RegionalBranch FromBranchSnapshot(RegionalBranchSnapshot branch, WorldState world)
    {
        var id = new RegionalBranchId(branch.Id);
        var parentId = new OrganizationId(branch.ParentId);
        var branchId = new OrganizationId(branch.BranchOrganizationId);
        if (world.RegionalBranches.Any(existing => existing.Id == id || existing.BranchOrganizationId == branchId
                || (existing.ParentId == parentId && existing.SiteId == branch.SiteId)))
            throw new InvalidDataException($"Regional branch {branch.Id} is duplicated, or its organization or site already has a branch link.");
        if (parentId == branchId || !world.Organizations.TryGetValue(parentId, out var parent) || !world.Organizations.TryGetValue(branchId, out var organization))
            throw new InvalidDataException($"Regional branch {branch.Id} refers to a missing organization or to one organization twice.");
        if (parent.ClubId != organization.ClubId)
            throw new InvalidDataException($"Regional branch {branch.Id} supports a different club from the organization that founded it.");
        if (!Enum.IsDefined(branch.Autonomy) || string.IsNullOrWhiteSpace(branch.SiteId) || string.IsNullOrWhiteSpace(branch.Locality)
            || (branch.AutonomyChanges ?? new()).Any(change => !Enum.IsDefined(change.From) || !Enum.IsDefined(change.To))
            || (branch.FailedIndependence ?? new()).Any(attempt => !Enum.IsDefined(attempt.Settlement) || attempt.LocalSupport >= attempt.LocalRequired)
            || (branch.Requests ?? new()).Any(request => request.Granted != request.Consent >= request.Required || request.Withheld.Any(member => !world.Characters.ContainsKey(new CharacterId(member)))))
            throw new InvalidDataException($"Regional branch {branch.Id} has an unknown autonomy or settlement, or a request or attempt whose answer does not match its counts.");
        BranchSplit? split = null;
        if (branch.Split is { } saved)
        {
            if (!Enum.IsDefined(saved.Kind) || !Enum.IsDefined(saved.Settlement) || saved.LocalSupport < saved.LocalRequired
                || (saved.Kind == SplitKind.Negotiated) != (saved.ParentConsent >= saved.ParentRequired) || saved.SettledAmount < 0
                || (saved.ObligationId is not null) != (saved.Settlement == AllocationSettlement.RepayLater && saved.SettledAmount > 0))
                throw new InvalidDataException($"Regional branch {branch.Id} has a split that its members did not back, whose kind does not match the consent, or whose settlement is inconsistent.");
            split = new BranchSplit(saved.On, saved.Kind, saved.Settlement, saved.FormerName, saved.LocalSupport, saved.LocalRequired, saved.ParentConsent,
                saved.ParentRequired, saved.SettledAmount, saved.ObligationId is { } obligation ? new RelationshipFactId(obligation) : null, new EventId(saved.HistoryId));
        }
        return new RegionalBranch(id, parentId, branchId, branch.SiteId, branch.Locality, branch.Venue ?? string.Empty, branch.FoundedOn, new EventId(branch.FoundingHistoryId))
        {
            Autonomy = branch.Autonomy,
            AutonomyChanges = (branch.AutonomyChanges ?? new()).Select(change => new BranchAutonomyChange(change.On, change.From, change.To, new EventId(change.HistoryId))).ToList(),
            Requests = (branch.Requests ?? new()).Select(request => new FundRedesignationRequest(request.On, new RestrictedFundId(request.FundId), request.FromPurposeId,
                request.ToPurposeId, request.Granted, request.Consent, request.Required, request.Withheld.Select(member => new CharacterId(member)).ToList(),
                new EventId(request.HistoryId))).ToList(),
            FailedIndependence = (branch.FailedIndependence ?? new()).Select(attempt => new BranchIndependenceAttempt(attempt.On, attempt.Settlement, attempt.LocalSupport,
                attempt.LocalRequired, new EventId(attempt.HistoryId))).ToList(),
            Split = split,
            Provenance = branch.Provenance ?? DataProvenance.Simulated
        };
    }

    private static void ValidateSplitObligation(RegionalBranch branch, WorldState world)
    {
        if (branch.Split is not { } split) return;
        var foundation = world.History.FindIndex(h => h.Id == branch.FoundingHistoryId);
        var at = world.History.FindIndex(h => h.Id == split.HistoryId);
        if (foundation < 0 || at <= foundation || world.History[foundation].Type != "BranchFounded" ||
            world.History[foundation].Date != branch.FoundedOn || !world.History[foundation].RelatedEntityIds
                .Take(2).SequenceEqual(new[] {branch.ParentId.Value,branch.BranchOrganizationId.Value}) ||
            world.History[at].Type != "OrganizationSplit" || world.History[at].Date != split.On ||
            split.On < branch.FoundedOn || split.On > world.CurrentDate || string.IsNullOrWhiteSpace(split.FormerName) ||
            !world.History[at].RelatedEntityIds.SequenceEqual(new[] {branch.Id.Value,branch.BranchOrganizationId.Value,branch.ParentId.Value}))
            throw new InvalidDataException("A separation lost its founding record or its parties.");
        var movements = world.RestrictedFunds.Where(f=>f.HolderId==branch.BranchOrganizationId &&
            f.GrantorId==branch.ParentId && f.Source==FundSource.Allocation).SelectMany(f=>f.Movements)
            .Where(m=>m.HistoryId==split.HistoryId).ToArray();
        var expected = split.Settlement == AllocationSettlement.ReturnUnspent ? FundMovementKind.Returned : FundMovementKind.Released;
        if (movements.Any(m=>m.On!=split.On || m.Kind!=expected) || movements.Sum(m=>m.Amount)!=split.SettledAmount)
            throw new InvalidDataException("The split settlement does not match the fund movements.");
        if (split.ObligationId is not { } obligationId) return;
        if (!world.RelationshipFacts.Any(fact => fact.Id == obligationId && fact.Kind == RelationshipFactKind.Obligation
                && fact.From == branch.BranchOrganizationId && fact.To == branch.ParentId
                && fact.Amount == split.SettledAmount && fact.SourceHistoryId == split.HistoryId))
            throw new InvalidDataException($"Regional branch {branch.Id.Value} refers to a repayment obligation that does not exist.");
    }

    /// <summary>
    /// A saved fund is rejected when it could be spent twice or hold money it never received: duplicate IDs, a missing or identical
    /// holder and grantor, an allocation without a grantor, a negative balance, a reused transaction, or a closed fund with money left.
    /// </summary>
    private static RestrictedFund FromFundSnapshot(RestrictedFundSnapshot fund, WorldState world)
    {
        var id = new RestrictedFundId(fund.Id);
        var holder = new OrganizationId(fund.HolderId);
        OrganizationId? grantor = fund.GrantorId is { } grantorId ? new OrganizationId(grantorId) : null;
        if (world.RestrictedFunds.Any(existing => existing.Id == id) || !world.Organizations.ContainsKey(holder) || !Enum.IsDefined(fund.Source)
            || string.IsNullOrWhiteSpace(fund.PurposeId))
            throw new InvalidDataException($"Restricted fund {fund.Id} is duplicated, incomplete, or held by a missing organization.");
        if ((fund.Source == FundSource.Allocation) != grantor is not null || (grantor is { } giver && (giver == holder || !world.Organizations.ContainsKey(giver))))
            throw new InvalidDataException($"Restricted fund {fund.Id} has a grantor that is missing, is its holder, or does not match its source.");
        var movements = (fund.Movements ?? new()).Select(m => new FundMovement(m.On, m.Kind, m.Amount, m.Description ?? string.Empty, m.TransactionId, new EventId(m.HistoryId))
        {
            ExpenseId = m.ExpenseId,
            FundingPurposeId = m.FundingPurposeId
        }).ToList();
        var used = world.RestrictedFunds.SelectMany(existing => existing.Movements).Select(m => m.TransactionId).ToHashSet();
        if (movements.Any(m => !Enum.IsDefined(m.Kind) || m.Amount <= 0 || used.Contains(m.TransactionId))
            || movements.Select(m => m.TransactionId).Distinct().Count() != movements.Count)
            throw new InvalidDataException($"Restricted fund {fund.Id} has a movement of unknown kind, a non-positive amount, or a reused transaction.");
        var account = holder.Value.ToString();
        foreach (var movement in movements)
        {
            if (movement.Kind == FundMovementKind.Credit && string.IsNullOrWhiteSpace(movement.FundingPurposeId))
                throw new InvalidDataException($"Restricted fund {fund.Id} has a credit without its original purpose.");
            var incoming = movement.Kind is FundMovementKind.Credit or FundMovementKind.Released;
            if (!IndexFor(world).Transactions[movement.TransactionId].Any(transaction => transaction.Date == movement.On
                    && (incoming ? transaction.Destination == account && transaction.Amount == movement.Amount
                        : transaction.Source == account && transaction.Amount == -movement.Amount)))
                throw new InvalidDataException($"Restricted fund {fund.Id} has a movement without its matching ledger entry.");
        }
        var restored = new RestrictedFund(id, holder, fund.PurposeId, fund.Source, grantor, fund.CreatedOn)
        {
            Movements = movements,
            Redesignations = (fund.Redesignations ?? new()).Select(r => new FundRedesignation(r.On, r.FromPurposeId, r.ToPurposeId, new EventId(r.HistoryId))).ToList(),
            ClosedOn = fund.ClosedOn
        };
        if (restored.Source==FundSource.Fundraising &&
            (restored.Redesignations.Count!=0 || movements.Any(m=>m.Kind==FundMovementKind.Credit && m.FundingPurposeId!=restored.PurposeId)))
            throw new InvalidDataException("A member donation cannot be redesignated.");
        if (restored.Balance < 0 || (restored.ClosedOn is not null && restored.Balance != 0))
            throw new InvalidDataException($"Restricted fund {fund.Id} has a negative balance, or is closed with money left in it.");
        return restored;
    }

    private static ExpensePayment FromPaymentSnapshot(ExpensePaymentSnapshot payment, WorldState world)
    {
        var organizationId = new OrganizationId(payment.OrganizationId);
        if (!world.Organizations.ContainsKey(organizationId) || string.IsNullOrWhiteSpace(payment.ExpenseId) || !Enum.IsDefined(payment.Source) || payment.Amount <= 0
            || world.ExpensePayments.Any(existing => existing.OrganizationId == organizationId && existing.ExpenseId == payment.ExpenseId))
            throw new InvalidDataException($"Expense payment {payment.ExpenseId} of organization {payment.OrganizationId} is duplicated, incomplete, or refers to a missing organization.");
        if ((payment.Source == PaymentSource.RestrictedFund) != payment.FundId is not null
            || (payment.FundId is { } fundId && !world.RestrictedFunds.Any(fund => fund.Id.Value == fundId && fund.HolderId == organizationId
                && fund.Movements.Any(m => m.TransactionId == payment.TransactionId))))
            throw new InvalidDataException($"Expense payment {payment.ExpenseId} of organization {payment.OrganizationId} refers to a fund it was not paid from.");
        return new ExpensePayment(organizationId, payment.ExpenseId, payment.PaidOn, payment.Amount, payment.Source,
            payment.FundId is { } id ? new RestrictedFundId(id) : null, payment.OffPurpose, payment.TransactionId, new EventId(payment.HistoryId));
    }

    private static FinancialReview FromReviewSnapshot(FinancialReviewSnapshot review, WorldState world)
    {
        var id = new FinancialReviewId(review.Id);
        var reviewer = new OrganizationId(review.ReviewerId);
        if (world.FinancialReviews.Any(existing => existing.Id == id) || !world.Organizations.ContainsKey(reviewer)
            || (review.TreasurerId is { } treasurer && !world.Characters.ContainsKey(new CharacterId(treasurer))))
            throw new InvalidDataException($"Financial review {review.Id} is duplicated or refers to a missing organization or treasurer.");
        var findings = (review.Findings ?? new()).Select(f => new ReviewFinding(new RestrictedFundId(f.FundId), new OrganizationId(f.HolderId), f.TransactionId, f.Amount, f.Established)).ToList();
        if (findings.Select(f => f.TransactionId).Distinct().Count() != findings.Count || findings.Any(f => f.Established != review.TreasurerId is not null
                || !world.RestrictedFunds.Any(fund => fund.Id == f.FundId && fund.HolderId == f.HolderId && fund.Movements.Any(m => m.TransactionId == f.TransactionId && m.Amount == f.Amount && m.Kind == FundMovementKind.OffPurposeSpend))))
            throw new InvalidDataException($"Financial review {review.Id} has a finding that does not match a recorded off-purpose spend or its treasurer.");
        var earlier = world.FinancialReviews.Where(existing => existing.ReviewerId == reviewer).SelectMany(existing => existing.Findings).Where(f => f.Established).Select(f => f.TransactionId).ToHashSet();
        if (findings.Any(f => f.Established && earlier.Contains(f.TransactionId)))
            throw new InvalidDataException($"Financial review {review.Id} establishes a finding its organization had already established.");
        return new FinancialReview(id, reviewer, review.On, review.TreasurerId is { } keeper ? new CharacterId(keeper) : null, findings, new EventId(review.HistoryId)) { Mandate = review.Mandate };
    }

    private static bool Bounded(params int[] values) => values.All(value => value is >= -100 and <= 100);

    private static SupporterBackground FromBackgroundSnapshot(SupporterBackgroundSnapshot background, WorldState world)
    {
        var id = new CharacterId(background.CharacterId);
        if (!world.Characters.ContainsKey(id) || world.SupporterBackgrounds.Any(existing => existing.CharacterId == id) || !Enum.IsDefined(background.Source))
            throw new InvalidDataException($"Supporter background {background.CharacterId} is duplicated, has an unknown source, or refers to a missing character.");
        var ties = (background.Ties ?? new()).Select(tie => new BackgroundTie(new CharacterId(tie.From), new CharacterId(tie.To), tie.Trust, tie.Affinity, tie.IsKnown)).ToList();
        if (ties.Any(tie => tie.From == tie.To || !world.Characters.ContainsKey(tie.From) || !world.Characters.ContainsKey(tie.To) || !Bounded(tie.Trust, tie.Affinity))
            || ties.Select(tie => (tie.From, tie.To)).Distinct().Count() != ties.Count)
            throw new InvalidDataException($"Supporter background {background.CharacterId} has a tie that is duplicated, out of range, or refers to a missing character.");
        return new SupporterBackground(id, background.Source, background.PublicRecord ?? string.Empty, background.StatedMotivation ?? string.Empty)
        {
            Ties = ties,
            Provenance = background.Provenance ?? DataProvenance.Unverified
        };
    }

    private static CharacterBelief FromBeliefSnapshot(CharacterBeliefSnapshot belief, WorldState world)
    {
        var id = new CharacterId(belief.CharacterId);
        if (!world.Characters.ContainsKey(id) || !Enum.IsDefined(belief.Dimension) || !Bounded(belief.Value)
            || world.CharacterBeliefs.Any(existing => existing.CharacterId == id && existing.Dimension == belief.Dimension))
            throw new InvalidDataException($"A belief of character {belief.CharacterId} is duplicated, out of range, of an unknown dimension, or refers to a missing character.");
        return new CharacterBelief(id, belief.Dimension, belief.Value, belief.IsDeclared) { Provenance = belief.Provenance ?? DataProvenance.Unverified };
    }

    /// <summary>
    /// A saved bid is rejected, and the whole load with it, when it would let a candidate be admitted twice or without the bid
    /// that qualifies them: an open bid must belong to a member who is still a candidate, and there is at most one per member.
    /// </summary>
    private static MembershipCandidacy FromCandidacySnapshot(CandidacySnapshot candidacy, WorldState world)
    {
        if (candidacy.Home != null && (candidacy.Recommendation == null || candidacy.Article?.Rule != PolicyPosition.Against))
            throw new InvalidDataException("A home reference needs a signed recommendation.");
        var id = new CandidacyId(candidacy.Id);
        var organizationId = new OrganizationId(candidacy.OrganizationId);
        var characterId = new CharacterId(candidacy.CharacterId);
        if (IndexFor(world).Candidacies[id].Count > 0 || !Enum.IsDefined(candidacy.Status)
            || (candidacy.AdmittedBy is { } route && !Enum.IsDefined(route)))
            throw new InvalidDataException($"Membership candidacy {candidacy.Id} is duplicated or has an unknown status or route.");
        if (!world.Organizations.TryGetValue(organizationId, out var organization) || !world.Characters.ContainsKey(characterId))
            throw new InvalidDataException($"Membership candidacy {candidacy.Id} refers to a missing organization or character.");
        var people = (candidacy.Refusals ?? new()).Append(candidacy.Recommendation).Append(candidacy.Waiver).Where(item => item is not null).Select(item => item!.CharacterId);
        if (people.Any(person => !world.Characters.ContainsKey(new CharacterId(person)))
            || (candidacy.Refusals ?? new()).Select(item => item.CharacterId).Distinct().Count() != (candidacy.Refusals?.Count ?? 0))
            throw new InvalidDataException($"Membership candidacy {candidacy.Id} names a missing member or records the same refusal twice.");
        var held = organization.Members.TryGetValue(characterId, out var status) ? status : (MembershipStatus?)null;
        var consistent = candidacy.Status switch
        {
            CandidacyStatus.Open => held == MembershipStatus.Candidate && candidacy.ResolvedOn is null && candidacy.AdmittedBy is null
                && !IndexFor(world).CandidaciesByMember[(organizationId, characterId)].Any(existing => existing.IsOpen),
            CandidacyStatus.Admitted => held is not null and not MembershipStatus.Candidate && candidacy.ResolvedOn is not null && candidacy.AdmittedBy is not null,
            _ => held is not MembershipStatus.Candidate && candidacy.ResolvedOn is not null && candidacy.AdmittedBy is null
        };
        if (!consistent)
            throw new InvalidDataException($"Membership candidacy {candidacy.Id} does not match the roster: its status, resolution, or a second open bid for the same member is inconsistent.");
        return new MembershipCandidacy(id, organizationId, characterId, candidacy.NominatedOn, new EventId(candidacy.NominationHistoryId))
        {
            NominatedByNpc = candidacy.NominatedByNpc,
            Article = candidacy.Article,
            Recommendation = candidacy.Recommendation is { } given
                ? new CandidacyRecommendation(new CharacterId(given.CharacterId), given.On, new EventId(given.HistoryId)) { Home = candidacy.Home } : null,
            Refusals = (candidacy.Refusals ?? new()).Select(item => new RecommendationRefusal(new CharacterId(item.CharacterId), item.On, new EventId(item.HistoryId))).ToList(),
            Waiver = candidacy.Waiver is { } waiver ? new AdmissionWaiver(new CharacterId(waiver.CharacterId), waiver.On, new EventId(waiver.HistoryId)) : null,
            Status = candidacy.Status,
            AdmittedBy = candidacy.AdmittedBy,
            ResolvedOn = candidacy.ResolvedOn,
            ResolutionHistoryId = candidacy.ResolutionHistoryId is { } historyId ? new EventId(historyId) : null
        };
    }

    private static PolicyDispute FromDisputeSnapshot(PolicyDisputeSnapshot dispute, WorldState world, int format)
    {
        var id = new PolicyDisputeId(dispute.Id);
        var organizationId = new OrganizationId(dispute.OrganizationId);
        var stances = (dispute.DeclaredStances ?? new()).Select(item => new DeclaredStance(new CharacterId(item.CharacterId), item.Position, item.DeclaredOn)).ToList();
        if (world.PolicyDisputes.Any(existing => existing.Id == id) || !world.Organizations.ContainsKey(organizationId)
            || !Enum.IsDefined(dispute.Dimension) || !Enum.IsDefined(dispute.Status) || string.IsNullOrWhiteSpace(dispute.PolicyId) || string.IsNullOrWhiteSpace(dispute.Title))
            throw new InvalidDataException($"Policy dispute {dispute.Id} is duplicated, incomplete, or refers to a missing organization.");
        if (stances.Any(stance => !world.Characters.ContainsKey(stance.CharacterId) || !Enum.IsDefined(stance.Position))
            || stances.Select(stance => stance.CharacterId).Distinct().Count() != stances.Count)
            throw new InvalidDataException($"Policy dispute {dispute.Id} has a stance that is duplicated, unknown, or held by a missing character.");
        var settled = dispute.Status == PolicyDisputeStatus.Settled;
        var lapsed = dispute.Status == PolicyDisputeStatus.Lapsed;
        if (settled != dispute.SettledPosition is PolicyPosition.For or PolicyPosition.Against
            || (settled || lapsed) != dispute.SettledOn is not null
            || (lapsed && (format < LapsedMotionFormatVersion || dispute.SettledPosition != null || dispute.SettledHistoryId == null))
            || (!settled && !lapsed && world.PolicyDisputes.Any(existing => existing.IsOpen && existing.OrganizationId == organizationId))
            || world.PolicyDisputes.Any(existing => existing.OrganizationId == organizationId && existing.PolicyId == dispute.PolicyId &&
                (format < CareerDutyFormatVersion || existing.SettledOn is not { } last || dispute.RaisedOn.DayNumber - last.DayNumber < 365)))
            throw new InvalidDataException($"Policy dispute {dispute.Id} has an inconsistent settlement, or its organization already has this question or another open one.");
        return new PolicyDispute(id, organizationId, dispute.PolicyId, dispute.Title, dispute.Dimension, dispute.ForWhenPositive, dispute.ForLabel,
            dispute.AgainstLabel, dispute.ForPrinciple, dispute.AgainstPrinciple, dispute.RaisedOn, new EventId(dispute.RaisedHistoryId))
        {
            Petition=dispute.Petition,
            DeclaredStances = stances,
            LastConsultedOn = dispute.LastConsultedOn,
            Status = dispute.Status,
            SettledPosition = dispute.SettledPosition,
            SettledOn = dispute.SettledOn,
            SettledHistoryId = dispute.SettledHistoryId is { } historyId ? new EventId(historyId) : null
        };
    }

    /// <summary>
    /// A saved leadership decision is rejected when it could reopen or duplicate a settled question: at most one is open per
    /// organization, and a concluded one must name a character recorded with that organization and known approach and outcome.
    /// </summary>
    private static LeadershipDecision FromDecisionSnapshot(LeadershipDecisionSnapshot decision, WorldState world)
    {
        var id = new LeadershipDecisionId(decision.Id);
        var organizationId = new OrganizationId(decision.OrganizationId);
        if (world.LeadershipDecisions.Any(existing => existing.Id == id) || !Enum.IsDefined(decision.Cause)
            || !world.Organizations.TryGetValue(organizationId, out var organization))
            throw new InvalidDataException($"Leadership decision {decision.Id} is duplicated, has an unknown cause, or refers to a missing organization.");
        if (decision.Outcome is null && world.LeadershipDecisions.Any(existing => existing.IsOpen && existing.OrganizationId == organizationId))
            throw new InvalidDataException($"Leadership decision {decision.Id} is a second open decision for the same organization.");
        if (decision.DisputeId is { } disputeId && !world.PolicyDisputes.Any(dispute => dispute.Id.Value == disputeId && dispute.OrganizationId == organizationId))
            throw new InvalidDataException($"Leadership decision {decision.Id} refers to a policy dispute its organization does not have.");

        bool Known(Guid? character) => character is not { } value || world.Characters.ContainsKey(new CharacterId(value));
        LeadershipSettlementTerms Terms(LeadershipTermsSnapshot terms)
        {
            if (!Known(terms.CandidateId) || !Known(terms.RoleOfferedTo) || (terms.PolicyCommitment is { } position && !Enum.IsDefined(position)))
                throw new InvalidDataException($"Leadership decision {decision.Id} has settlement terms naming a missing character or an unknown position.");
            return new LeadershipSettlementTerms(new CharacterId(terms.CandidateId), terms.PolicyCommitment,
                terms.RoleOfferedTo is { } offered ? new CharacterId(offered) : null);
        }

        var attempts = (decision.FailedAttempts ?? new()).Select(attempt =>
        {
            if (attempt.Withheld.Any(member => !Known(member)) || attempt.ConsentWeight >= attempt.RequiredWeight)
                throw new InvalidDataException($"Leadership decision {decision.Id} records a refused settlement that was not refused or names a missing member.");
            return new LeadershipAttempt(attempt.On, Terms(attempt.Terms), attempt.ConsentWeight, attempt.RequiredWeight, attempt.TotalWeight,
                attempt.Withheld.Select(member => new CharacterId(member)).ToList(), new EventId(attempt.HistoryId));
        }).ToList();

        LeadershipOutcome? outcome = null;
        if (decision.Outcome is { } saved)
        {
            if (!Enum.IsDefined(saved.Kind) || !Enum.IsDefined(saved.Approach) || !Enum.IsDefined(saved.Governance) || saved.Legitimacy is < 0 or > 100
                || !organization.Members.ContainsKey(new CharacterId(saved.LeaderId))
                || saved.Ballots.Any(ballot => !Known(ballot.VoterId) || !Known(ballot.ChoiceId))
                || saved.Disagreements.Any(item => !Known(item.CharacterId))
                || (saved.Kind == LeadershipOutcomeKind.Succession) != saved.SuccessionHistoryId is not null)
                throw new InvalidDataException($"Leadership decision {decision.Id} has an outcome that is unknown, out of range, or names someone not recorded with its organization.");
            outcome = new LeadershipOutcome(saved.Kind, new CharacterId(saved.LeaderId), saved.Approach, saved.Governance, saved.Legitimacy,
                saved.Ballots.Select(ballot => new LeadershipBallot(new CharacterId(ballot.VoterId), ballot.ChoiceId is { } choice ? new CharacterId(choice) : null, ballot.Weight)).ToList(),
                saved.Terms is null ? null : Terms(saved.Terms),
                saved.Disagreements.Select(item => new LeadershipDisagreement(new CharacterId(item.CharacterId), item.Reason, item.Voiced)).ToList(),
                saved.ConcludedOn, new EventId(saved.HistoryId), saved.SuccessionHistoryId is { } succession ? new EventId(succession) : null) { Election=saved.Election };
        }

        if (!Known(decision.IncumbentAtOpening) || !Known(decision.ChallengerId))
            throw new InvalidDataException($"Leadership decision {decision.Id} names a missing incumbent or challenger.");
        return new LeadershipDecision(id, organizationId, decision.OpenedOn, decision.Cause, new EventId(decision.OpenedHistoryId))
        {
            IncumbentAtOpening = decision.IncumbentAtOpening is { } incumbent ? new CharacterId(incumbent) : null,
            ChallengerId = decision.ChallengerId is { } challenger ? new CharacterId(challenger) : null,
            DisputeId = decision.DisputeId is { } linked ? new PolicyDisputeId(linked) : null,
            FailedAttempts = attempts,
            Outcome = outcome
        };
    }

    private static LeadershipTermsSnapshot ToSnapshot(LeadershipSettlementTerms terms) =>
        new(terms.CandidateId.Value, terms.PolicyCommitment, terms.RoleOfferedTo?.Value);

    private static RelationshipFact FromFactSnapshot(RelationshipFactSnapshot fact, WorldState world)
    {
        var id = new RelationshipFactId(fact.Id);
        var from = new OrganizationId(fact.From);
        OrganizationId? to = fact.To is { } toId ? new OrganizationId(toId) : null;
        if (world.RelationshipFacts.Any(existing => existing.Id == id) || !Enum.IsDefined(fact.Kind) || !Enum.IsDefined(fact.Visibility))
            throw new InvalidDataException($"Relationship fact {fact.Id} is duplicated or has an unknown kind or visibility.");
        if (!world.Organizations.ContainsKey(from) || (to is { } target && (target == from || !world.Organizations.ContainsKey(target))))
            throw new InvalidDataException($"Relationship fact {fact.Id} refers to a missing organization or to one organization twice.");
        if (fact.Amount < 0 || fact.Severity is < 0 or > 100 || (fact.Kind == RelationshipFactKind.Grievance && to is null)
            || string.IsNullOrWhiteSpace(fact.Description))
            throw new InvalidDataException($"Relationship fact {fact.Id} has an invalid amount, severity, target, or description.");
        return new RelationshipFact(id, fact.Kind, from, to, fact.Description, fact.RecordedOn, fact.Visibility)
        {
            Amount = fact.Amount,
            DueOn = fact.DueOn,
            Severity = fact.Severity,
            SourceHistoryId = fact.SourceHistoryId is { } historyId ? new EventId(historyId) : null,
            ResolvedOn = fact.ResolvedOn,
            DefaultedOn = fact.DefaultedOn,
            Provenance = fact.Provenance ?? DataProvenance.Simulated
        };
    }

    private static HiddenMotive FromMotiveSnapshot(HiddenMotiveSnapshot motive, WorldState world)
    {
        var id = new HiddenMotiveId(motive.Id);
        if (world.HiddenMotives.Any(existing => existing.Id == id) || !Enum.IsDefined(motive.Kind)
            || !world.Characters.ContainsKey(new CharacterId(motive.HolderId)) || !world.Organizations.ContainsKey(new OrganizationId(motive.OrganizationId)))
            throw new InvalidDataException($"Hidden motive {motive.Id} is duplicated, has an unknown kind, or refers to a missing holder or organization.");
        return new HiddenMotive(id, new CharacterId(motive.HolderId), new OrganizationId(motive.OrganizationId), motive.Kind,
            motive.PublicStance, motive.PrivateReality, motive.Since)
        {
            EndedOn = motive.EndedOn,
            Provenance = motive.Provenance ?? DataProvenance.Simulated
        };
    }

    private static InformationLead FromLeadSnapshot(InformationLeadSnapshot lead, WorldState world)
    {
        var id = new InformationLeadId(lead.Id);
        if (world.InformationLeads.Any(existing => existing.Id == id) || !Enum.IsDefined(lead.Topic) || !Enum.IsDefined(lead.Basis)
            || !world.Organizations.ContainsKey(new OrganizationId(lead.SubjectId))
            || !world.Characters.ContainsKey(new CharacterId(lead.SourceId)) || !world.Characters.ContainsKey(new CharacterId(lead.SecondSourceId)))
            throw new InvalidDataException($"Information lead {lead.Id} is duplicated, has an unknown topic or basis, or refers to a missing subject or source.");
        var basisValid = lead.Basis switch
        {
            LeadBasisKind.HiddenMotive => world.HiddenMotives.Any(motive => motive.Id.Value == lead.BasisId),
            LeadBasisKind.RelationshipFact => world.RelationshipFacts.Any(fact => fact.Id.Value == lead.BasisId),
            _ => lead.BasisId is null
        };
        if (!basisValid)
            throw new InvalidDataException($"Information lead {lead.Id} refers to a basis that does not exist.");
        return new InformationLead(id, new OrganizationId(lead.SubjectId), lead.Topic, lead.Statement, lead.Basis, lead.BasisId,
            new CharacterId(lead.SourceId), lead.SourceChannel, new CharacterId(lead.SecondSourceId), lead.SecondSourceChannel, lead.Order)
        {
            ImpliedTrust = lead.ImpliedTrust,
            ImpliedReliability = lead.ImpliedReliability,
            ImpliedAffinity = lead.ImpliedAffinity,
            Provenance = lead.Provenance ?? DataProvenance.Simulated
        };
    }

    /// <summary>A claim must belong to an existing observer, concern another existing organization, and match its lead's subject.</summary>
    private static KnowledgeClaim FromClaimSnapshot(KnowledgeClaimSnapshot claim, WorldState world)
    {
        var id = new KnowledgeClaimId(claim.Id);
        var observer = new OrganizationId(claim.ObserverId);
        var subject = new OrganizationId(claim.SubjectId);
        var leadId = new InformationLeadId(claim.LeadId);
        if (world.KnowledgeClaims.Any(existing => existing.Id == id || (existing.ObserverId == observer && existing.LeadId == leadId)))
            throw new InvalidDataException($"Knowledge claim {claim.Id} is duplicated.");
        if (observer == subject || !world.Organizations.ContainsKey(observer) || !world.Organizations.ContainsKey(subject))
            throw new InvalidDataException($"Knowledge claim {claim.Id} refers to a missing organization or to its own observer.");
        if (world.InformationLeads.SingleOrDefault(lead => lead.Id == leadId) is not { } lead || lead.SubjectId != subject)
            throw new InvalidDataException($"Knowledge claim {claim.Id} refers to a missing lead or to a lead about another organization.");
        if (!Enum.IsDefined(claim.Status) || !Enum.IsDefined(claim.Topic) || claim.Evidence is null
            || claim.Evidence.Any(item => !Enum.IsDefined(item.Method) || !Enum.IsDefined(item.Finding)))
            throw new InvalidDataException($"Knowledge claim {claim.Id} has an unknown status, topic, or evidence.");
        return new KnowledgeClaim(id, observer, subject, leadId, claim.Topic, claim.Statement, claim.LearnedOn)
        {
            Status = claim.Status,
            Evidence = claim.Evidence.Select(item => new ClaimEvidence(item.On, item.Method, item.Finding,
                item.SourceId is { } source ? new CharacterId(source) : null, item.Summary, new EventId(item.HistoryId))).ToList()
        };
    }

    private static ChoreographyProposal FromProposalSnapshot(ChoreographyProposalSnapshot proposal, WorldState world)
    {
        var id = new ChoreographyProposalId(proposal.Id);
        var proposerId = new OrganizationId(proposal.ProposerId);
        var partnerId = new OrganizationId(proposal.PartnerId);
        var fixtureId = new FixtureId(proposal.FixtureId);
        if (!world.Organizations.ContainsKey(proposerId) || !world.Organizations.ContainsKey(partnerId) || proposerId == partnerId
            || world.Fixtures.All(fixture => fixture.Id != fixtureId))
            throw new InvalidDataException($"Choreography proposal {proposal.Id} refers to a missing organization or fixture, or to one organization twice.");
        if (!Enum.IsDefined(proposal.Response) || string.IsNullOrWhiteSpace(proposal.LayoutId)
            || world.ChoreographyProposals.Any(existing => existing.Id == id))
            throw new InvalidDataException($"Choreography proposal {proposal.Id} is duplicated or has no valid layout or response.");
        return new ChoreographyProposal(id, fixtureId, proposerId, partnerId, proposal.LayoutId, proposal.ProposerCost, proposal.PartnerCost,
            proposal.ProposedOn, proposal.Response, proposal.DeclineReason, new EventId(proposal.HistoryId))
            { Reference=proposal.Reference };
    }

    /// <summary>
    /// A saved choreography is rejected, and the whole load with it, when it would let the game count or charge something twice or
    /// claim an outcome that could not have happened: a missing organization or fixture, an away or unrelated fixture, an
    /// organization involved in two displays at one fixture, a partner without its accepted proposal, an outcome for an unplayed
    /// fixture, or a participant listed twice.
    /// </summary>
    private static Choreography FromChoreographySnapshot(ChoreographySnapshot choreography, WorldState world, int version)
    {
        var organizationId = new OrganizationId(choreography.OrganizationId);
        var fixtureId = new FixtureId(choreography.FixtureId);
        var fixture = world.Fixtures.SingleOrDefault(item => item.Id == fixtureId);
        if (!world.Organizations.TryGetValue(organizationId, out var organization) || fixture is null)
            throw new InvalidDataException($"Choreography {choreography.Id} refers to a missing organization or fixture.");
        if (fixture.HomeClubId != organization.ClubId)
            throw new InvalidDataException($"Choreography {choreography.Id} is not for a home fixture of its organization.");
        if (string.IsNullOrWhiteSpace(choreography.LayoutId) || choreography.MinimumParticipants < 1 || choreography.Cost < 0
            || choreography.Pattern is null)
            throw new InvalidDataException($"Choreography {choreography.Id} has no valid layout or terms.");

        ChoreographyPartnerTerms? partner = null;
        if (choreography.Partner is { } terms)
        {
            var partnerId = new OrganizationId(terms.OrganizationId);
            var proposalId = new ChoreographyProposalId(terms.ProposalId);
            if (partnerId == organizationId || !world.Organizations.TryGetValue(partnerId, out var partnerOrganization)
                || partnerOrganization.ClubId != fixture.HomeClubId || terms.Cost < 0)
                throw new InvalidDataException($"Choreography {choreography.Id} has an invalid partner.");
            if (!world.ChoreographyProposals.Any(proposal => proposal.Id == proposalId && proposal.Response == ProposalResponse.Accepted
                    && proposal.FixtureId == fixtureId && proposal.ProposerId == organizationId && proposal.PartnerId == partnerId))
                throw new InvalidDataException($"Choreography {choreography.Id} has a partner without a matching accepted proposal.");
            partner = new ChoreographyPartnerTerms(partnerId, proposalId, terms.Cost, terms.TransactionId);
        }

        var id = new ChoreographyId(choreography.Id);
        if (world.Choreographies.Any(existing => existing.Id == id || (existing.FixtureId == fixtureId
                && (existing.Involves(organizationId) || (partner is not null && existing.Involves(partner.OrganizationId))))))
            throw new InvalidDataException($"Choreography {choreography.Id} duplicates another or involves an organization already committed at the same fixture.");

        var design = ValidateDesignTerms(choreography, world, organizationId, fixture);
        var cancellation = ReadChoreographyCancellation(choreography, fixture, world, version);
        ChoreographyOutcome? outcome = null;
        if (choreography.Outcome is { } saved)
        {
            var own = saved.OrganizerParticipantIds.Select(value => new CharacterId(value)).ToList();
            var theirs = saved.PartnerParticipantIds.Select(value => new CharacterId(value)).ToList();
            if (fixture.Result is null || !Enum.IsDefined(saved.Result))
                throw new InvalidDataException($"Choreography {choreography.Id} has an outcome for an unplayed fixture or an unknown result.");
            if (own.Concat(theirs).Distinct().Count() != own.Count + theirs.Count || (partner is null && theirs.Count > 0))
                throw new InvalidDataException($"Choreography {choreography.Id} counts a participant twice or lists partner participants without a partner.");
            if ((design is null && saved.Quality is not null) || (design is not null
                && (saved.Quality is null or < 0 or > 100 || own.Count + theirs.Count > design.Capacity)))
                throw new InvalidDataException($"Choreography {choreography.Id} has a quality or attendance inconsistent with its design.");
            outcome = new ChoreographyOutcome(saved.ResolvedOn, saved.Result, own, theirs, new EventId(saved.HistoryId),
                saved.RelationshipHistoryId is { } relationshipHistoryId ? new EventId(relationshipHistoryId) : null) { Quality = saved.Quality };
        }

        return new Choreography(id, organizationId, fixtureId, choreography.LayoutId, choreography.LayoutLabel ?? choreography.LayoutId,
            choreography.Pattern.ToList(), choreography.MinimumParticipants, choreography.Cost, choreography.ConfirmedOn,
            choreography.TransactionId, new EventId(choreography.ConfirmationHistoryId))
        {
            Partner = partner,
            Cancellation = cancellation,
            Outcome = outcome,
            Edition = choreography.Edition,
            SecondSector = choreography.SecondSector,
            FollowUp = choreography.FollowUp,
            ClubPayment = choreography.ClubPayment,
            Design = design
        };
    }

    private static OrganizationRelationship FromOrganizationRelationshipSnapshot(OrganizationRelationshipSnapshot relationship, WorldState world)
    {
        var from = new OrganizationId(relationship.From);
        var to = new OrganizationId(relationship.To);
        if (from == to || !world.Organizations.ContainsKey(from) || !world.Organizations.ContainsKey(to))
            throw new InvalidDataException($"Organization relationship {relationship.From} -> {relationship.To} refers to a missing organization or to itself.");
        if (world.OrganizationRelationships.Any(existing => existing.From == from && existing.To == to))
            throw new InvalidDataException($"Organization relationship {relationship.From} -> {relationship.To} is saved twice.");
        if (new[] { relationship.Trust, relationship.Affinity, relationship.Reliability }.Any(value => value is < -100 or > 100))
            throw new InvalidDataException($"Organization relationship {relationship.From} -> {relationship.To} has a value outside -100..100.");
        return new OrganizationRelationship(from, to, relationship.Trust, relationship.Affinity, relationship.Reliability)
        {
            LastChangedOn = relationship.LastChangedOn,
            LastHistoryId = relationship.LastHistoryId is { } historyId ? new EventId(historyId) : null
        };
    }

    private static MatchdayPlanSnapshot ToPlanSnapshot(MatchdayPlan plan) =>
        new(plan.Id.Value, plan.OrganizationId.Value, plan.FixtureId.Value, plan.OptionId, plan.Venue, plan.Cost, plan.Capacity,
            plan.ConfirmedOn, plan.TransactionId, plan.ConfirmationHistoryId.Value,
            plan.Outcome is not { } outcome
                ? null
                : new MatchdayOutcomeSnapshot(outcome.ResolvedOn, outcome.EligibleRoster,
                    outcome.Attendees.Select(id => id.Value).ToList(), outcome.LeftBehind.Select(id => id.Value).ToList(),
                    outcome.HistoryId.Value),
            plan.Cancellation is not { } cancellation
                ? null
                : new MatchdayCancellationSnapshot(cancellation.CancelledOn, cancellation.Refund, cancellation.RefundTransactionId,
                    cancellation.HistoryId.Value),plan.AdmissionVote,plan.Place);

    /// <summary>
    /// A cancellation is accepted only with everything it claims. The booking it withdraws from must be away travel that was
    /// never resolved, still carrying its own payment and confirmation record exactly as booked. The cancellation must fall
    /// between the booking and the day before the fixture, its refund must be what the terms give for that date, a refund must
    /// have exactly one matching ledger entry (and no entry when nothing was due), and the dated record must name the plan, its
    /// organization, its fixture, the original payment, the confirmation and the refund.
    /// </summary>
    private static MatchdayPlanCancellation? FromCancellationSnapshot(MatchdayPlanSnapshot plan, Fixture fixture, WorldState world, int version)
    {
        if (plan.Cancellation is not { } saved) return null;
        if (version < AwayTravelCancellationFormatVersion)
            throw new InvalidDataException($"Format version {version} cannot contain cancelled away travel.");
        if (plan.Venue != MatchdayVenue.Away || plan.Outcome is not null || saved.CancelledOn < plan.ConfirmedOn
            || saved.CancelledOn >= fixture.Date || saved.CancelledOn > world.CurrentDate)
            throw new InvalidDataException($"Matchday plan {plan.Id} has a cancellation that its booking, fixture date, or outcome does not allow.");

        var owner = plan.OrganizationId.ToString();
        var index = IndexFor(world);
        var bookingPayments = index.Transactions[plan.TransactionId];
        var confirmations = index.History[new EventId(plan.ConfirmationHistoryId)];
        if (bookingPayments.Count != 1 || bookingPayments[0].Date != plan.ConfirmedOn || bookingPayments[0].Amount != -plan.Cost
            || bookingPayments[0].Source != owner || bookingPayments[0].Category != AwayTravelLedgerCategory
            || confirmations.Count != 1 || confirmations[0].Type != MatchdayPlanConfirmedHistoryType || confirmations[0].Date != plan.ConfirmedOn
            || confirmations[0].RelatedEntityIds is not { } confirmed || !confirmed.Contains(plan.Id) || !confirmed.Contains(plan.TransactionId))
            throw new InvalidDataException($"Cancelled matchday plan {plan.Id} lacks its original booking payment or confirmation record.");

        var expected = MatchdayPlanCancellation.RefundFor(plan.Cost, saved.CancelledOn, fixture.Date);
        if (saved.Refund != expected || (expected > 0) != (saved.RefundTransactionId is not null))
            throw new InvalidDataException($"Cancelled matchday plan {plan.Id} has a refund that does not follow its cancellation terms.");
        if (saved.RefundTransactionId is { } refundId)
        {
            var refunds = index.Transactions[refundId];
            if (refundId == plan.TransactionId || refunds.Count != 1 || refunds[0].Date != saved.CancelledOn || refunds[0].Amount != expected
                || refunds[0].Destination != owner || refunds[0].Category != MatchdayPlanCancellation.RefundLedgerCategory)
                throw new InvalidDataException($"Cancelled matchday plan {plan.Id} has no single matching refund payment.");
        }

        var records = index.History[new EventId(saved.HistoryId)];
        if (records.Count != 1 || records[0].Type != MatchdayPlanCancellation.HistoryType || records[0].Date != saved.CancelledOn
            || records[0].RelatedEntityIds is not { } named
            || new[] { plan.Id, plan.OrganizationId, plan.FixtureId, plan.TransactionId, plan.ConfirmationHistoryId }.Any(id => !named.Contains(id))
            || (saved.RefundTransactionId is { } paid && !named.Contains(paid)))
            throw new InvalidDataException($"Cancelled matchday plan {plan.Id} has no matching cancellation record.");

        return new MatchdayPlanCancellation(saved.CancelledOn, saved.Refund, saved.RefundTransactionId, new EventId(saved.HistoryId));
    }

    /// <summary>
    /// Every cancellation record and every refund payment in the campaign belongs to exactly one cancelled plan, so a booking
    /// cannot be cancelled or refunded twice and no refund exists without a cancellation.
    /// </summary>
    private static void ValidateAwayTravelCancellations(WorldState world)
    {
        var cancellations = world.MatchdayPlans.Select(plan => plan.Cancellation).OfType<MatchdayPlanCancellation>().ToList();
        var refunds = cancellations.Where(item => item.RefundTransactionId is not null).Select(item => item.RefundTransactionId!.Value).ToList();
        if (world.History.Count(item => item.Type == MatchdayPlanCancellation.HistoryType) != cancellations.Count
            || cancellations.Select(item => item.HistoryId).Distinct().Count() != cancellations.Count
            || world.Transactions.Count(item => item.Category == MatchdayPlanCancellation.RefundLedgerCategory) != refunds.Count
            || refunds.Distinct().Count() != refunds.Count)
            throw new InvalidDataException("A cancelled away booking does not have a unique matching refund and record.");
    }

    // A receipt for an attended fixture must lead back to the same payment,
    // confirmation, match and result, including on national team trips.
    private static bool PaidVisit(LoadIndex index, MatchdayPlan plan, OrganizationId group, Guid visit)
    {
        if (plan.Id.Value == Guid.Empty || plan.OrganizationId != group || plan.Cost <= 0m || plan.Cancellation is not null
            || plan.Outcome is not { } outcome || outcome.HistoryId.Value != visit || visit == Guid.Empty
            || outcome.Attendance > plan.Capacity
            || index.Fixtures[plan.FixtureId] is not [{ Result: not null } fixture]
            || fixture.Date != outcome.ResolvedOn || plan.ConfirmedOn >= fixture.Date
            || plan.TransactionId == Guid.Empty || index.Transactions[plan.TransactionId] is not [var debit]
            || debit.Amount != -plan.Cost || debit.Source != group.Value.ToString() || debit.Date != plan.ConfirmedOn
            || debit.Category != (plan.Venue == MatchdayVenue.Home ? "Matchday preparation" : AwayTravelLedgerCategory)
            || index.History[plan.ConfirmationHistoryId] is not [{ Type: MatchdayPlanConfirmedHistoryType } confirmed]
            || confirmed.Date != plan.ConfirmedOn || confirmed.RelatedEntityIds is null || !confirmed.RelatedEntityIds.SequenceEqual(
                new[] { plan.Id.Value, group.Value, fixture.Id.Value, plan.TransactionId })
            || index.History[outcome.HistoryId] is not [{ Type: "MatchdayOutcome" } played] || played.Date != fixture.Date
            || played.RelatedEntityIds?.ToArray() is not [var planId, var owner, var game, var resultId]
            || planId != plan.Id.Value || owner != group.Value || game != fixture.Id.Value
            || index.History[new EventId(resultId)] is not [{ Type: "FixtureResult" } result]
            || result.Date != fixture.Date || result.RelatedEntityIds is null) return false;
        return result.RelatedEntityIds.SequenceEqual(new[] { fixture.Id.Value, fixture.HomeClubId.Value, fixture.AwayClubId.Value });
    }

    private static void CheckRegionalTravel(int version,WorldState world)
    {
        bool zellij=world.CircuitOrigin?.Key==LeagueCalendar.Zellij;
        if(zellij && version<ZellijVersion || !zellij && version==ZellijVersion)
            throw new InvalidDataException("This format requires the Zellij register.");
        bool varzea=world.CircuitOrigin?.Key==LeagueCalendar.Varzea;
        if(varzea && version<VarzeaVersion || !varzea && version==VarzeaVersion)
            throw new InvalidDataException("This format requires the Várzea register.");
        bool carmel=world.CircuitOrigin?.Key==LeagueCalendar.Carmel;
        if(carmel && version<CarmelVersion || !carmel && version==CarmelVersion)
            throw new InvalidDataException("This format requires the Carmel register.");
        bool filigrana=world.CircuitOrigin?.Key==LeagueCalendar.Filigrana;
        if(filigrana && version<FiligranaVersion || !filigrana && version==FiligranaVersion)
            throw new InvalidDataException("This draw requires the Filigrana register.");
        bool vatra=world.CircuitOrigin?.Key==LeagueCalendar.Vatra;
        if(vatra && version<VatraVersion || !vatra && version==VatraVersion)
            throw new InvalidDataException("This draw requires the Vatra register.");
        bool turna=world.CircuitOrigin?.Key==LeagueCalendar.Turna;
        if(turna && version<TurnaVersion || !turna && version==TurnaVersion)
            throw new InvalidDataException("The Turkish draw needs the playoff calendar.");
        bool island=world.CircuitOrigin?.Key==LeagueCalendar.Mesaoria;
        if(island && version<MesaoriaVersion || !island && version==MesaoriaVersion)
            throw new InvalidDataException("The island season needs its calendar.");
        bool coachNetwork=world.Calendars.Any(calendar=>calendar.CoachNetwork);
        var index=IndexFor(world);
        foreach(var plan in world.MatchdayPlans)
        {
            bool solo=plan.OptionId==LeagueCalendar.PlayoffSeat;
            bool bus=plan.OptionId==LeagueCalendar.LocalBus || solo;
            if (solo)
            {
                if (!turna || index.Fixtures[plan.FixtureId] is not [var game] || !LeagueCalendar.IsPlayoffGame(game) ||
                    !world.Organizations.TryGetValue(plan.OrganizationId,out var party) ||
                    CityJourneyRegistry.ForVisitor(world,party.ClubId,game) is not { } pair ||
                    game.Date.DayNumber-plan.ConfirmedOn.DayNumber<pair.Journey.BookingDays ||
                    plan.Cost!=world.EconomyAt(party.ClubId,plan.ConfirmedOn,party.Id)
                        .Quote(LeagueCalendar.SingleSeat(pair.Journey.Kilometres),true) ||
                    index.History[plan.ConfirmationHistoryId] is not [var record] ||
                    record.Date!=plan.ConfirmedOn || record.Type!=MatchdayPlanConfirmedHistoryType ||
                    !record.RelatedEntityIds.SequenceEqual([plan.Id.Value,party.Id.Value,game.Id.Value,plan.TransactionId]) ||
                    plan.Outcome is {Attendance:>1} || plan.Outcome?.Attendees.Count>1)
                    throw new InvalidDataException("A single playoff seat needs an eligible route and one paid reservation.");
            }
            if(!coachNetwork && !bus && !turna && !zellij) continue;
            bool local=world.Organizations.TryGetValue(plan.OrganizationId,out var owner) &&
                index.Fixtures[plan.FixtureId] is [var match] && CityJourneyRegistry.RegularBus(world,owner.ClubId,match);
            if((coachNetwork || zellij) && local && plan.Venue==MatchdayVenue.Away && plan.OptionId is not (LeagueCalendar.LocalBus or "away-charter" or "away-fleet"))
                throw new InvalidDataException("No rail or mixed allocations in this coach pool.");
            // Preserve paid Turna rail receipts issued before the corridor restriction.
            if(!bus && !local && !turna) continue;
            var charges=index.Transactions[plan.TransactionId];
            if(bus && (!local || plan.Venue!=MatchdayVenue.Away || plan.Capacity!=(solo ? 1 : LeagueCalendar.BusSeats) ||
                charges.Count!=1 || charges[0].Amount!=-plan.Cost || charges[0].Date!=plan.ConfirmedOn ||
                charges[0].Category!=AwayTravelLedgerCategory || charges[0].Source!=plan.OrganizationId.Value.ToString()) ||
                charges.Any(t=>t.Destination==LeagueCalendar.BusFare)!=(bus && !solo) ||
                charges.Any(t=>t.Destination==LeagueCalendar.PlayoffFare)!=solo)
                throw new InvalidDataException("Invalid regional bus allocation or receipt.");
        }
        if(world.Career is not { } career) return;
        foreach(var trip in career.Trips)
        {
            if(zellij && trip.Travel==PersonalTravel.AwayRail &&
                (index.Fixtures[trip.FixtureId] is not [var rail] ||
                 CityJourneyRegistry.RegularBus(world,world.ClubAtEntry(career,trip.BookedOn,trip.BookedId),rail)))
                throw new InvalidDataException("This trip is outside the Zellij rail corridor.");
            if(coachNetwork && trip.Travel==PersonalTravel.AwayRail)
                throw new InvalidDataException("No rail in the local coach pool.");
            if(trip.Travel==PersonalTravel.AwayBus &&
                ((!turna && !coachNetwork && !zellij) || index.Fixtures[trip.FixtureId] is not [var ticket] ||
                 !CityJourneyRegistry.RegularBus(world,world.ClubAtEntry(career,trip.BookedOn,trip.BookedId),ticket)))
                throw new InvalidDataException("Unavailable personal transport for this circuit.");
        }
    }

    private static MatchdayPlan FromPlanSnapshot(MatchdayPlanSnapshot plan, WorldState world, int version)
    {
        var organizationId = new OrganizationId(plan.OrganizationId);
        var fixtureId = new FixtureId(plan.FixtureId);
        var index = IndexFor(world);
        var fixture = index.Fixtures[fixtureId].SingleOrDefault();
        if (!world.Organizations.TryGetValue(organizationId, out var organization) || fixture is null)
            throw new InvalidDataException($"Matchday plan {plan.Id} refers to a missing organization or fixture.");
        if (world.SupporterVenueOf(organization, fixture) != plan.Venue)
            throw new InvalidDataException($"Matchday plan {plan.Id} uses the wrong side of its fixture.");
        if (index.Bookings[(organizationId, fixtureId)].Count > 0)
            throw new InvalidDataException($"Matchday plan {plan.Id} duplicates an existing plan for the same organization and fixture.");
        if (plan.OptionId is CombinedTravel.Domestic or CombinedTravel.International)
        {
            var paid = index.Transactions[plan.TransactionId];
            var events = index.History[new EventId(plan.ConfirmationHistoryId)];
            if (plan.Venue != MatchdayVenue.Away || plan.Cost <= 0 || plan.ConfirmedOn > world.CurrentDate
                || fixture.Date.DayNumber - plan.ConfirmedOn.DayNumber < (plan.OptionId == CombinedTravel.International ? 3 : 1)
                || CombinedTravel.FromReceipt(plan.OptionId, plan.Capacity) is not { } bundle
                || paid.Count != 1 || paid[0].Amount != -plan.Cost || paid[0].Date != plan.ConfirmedOn
                || paid[0].Source != plan.OrganizationId.ToString() || paid[0].Destination != bundle.ReceiptLabel
                || paid[0].Category != AwayTravelLedgerCategory
                || events.Count != 1 || events[0].Type != MatchdayPlanConfirmedHistoryType || events[0].Date != plan.ConfirmedOn
                || events[0].RelatedEntityIds is not { } refs
                || new[] { plan.Id, plan.OrganizationId, plan.FixtureId, plan.TransactionId }.Any(id => !refs.Contains(id))
                || plan.Outcome is { } result && (result.AttendeeIds.Count > bundle.Capacity
                    || result.AttendeeIds.Distinct().Count() != result.AttendeeIds.Count))
                throw new InvalidDataException($"Combined booking {plan.Id} does not match its fare, seat blocks, payment or confirmation.");
        }
        return new MatchdayPlan(new MatchdayPlanId(plan.Id), organizationId, fixtureId, plan.OptionId, plan.Venue, plan.Cost, plan.Capacity,
            plan.ConfirmedOn, plan.TransactionId, new EventId(plan.ConfirmationHistoryId))
        {
            Outcome = plan.Outcome is not { } outcome
                ? null
                : new MatchdayOutcome(outcome.ResolvedOn, outcome.EligibleRoster,
                    outcome.AttendeeIds.Select(id => new CharacterId(id)).ToList(),
                    outcome.LeftBehindIds.Select(id => new CharacterId(id)).ToList(), new EventId(outcome.HistoryId)),
            AdmissionVote=plan.AdmissionVote,
            Place=plan.Place,
            Cancellation = FromCancellationSnapshot(plan, fixture, world, version)
        };
    }

    private static EventDefinitionSnapshot ToSnapshot(EventDefinition definition) =>
        new(definition.Id.Value, definition.Title, definition.Trigger, definition.Eligibility,
            definition.Choices.Select(choice => new EventChoiceSnapshot(choice.Id, choice.Label,
                choice.Effects.Select(effect => new EventEffectSnapshot(effect.Kind, effect.TrustDelta, effect.AffinityDelta,
                    effect.ConfidenceDelta, effect.FinancialDelta, effect.Days)).ToList(), choice.RequiresCorroboratedTopic)).ToList(), definition.Repeatable);

    private static EventDefinition FromSnapshot(EventDefinitionSnapshot definition) =>
        new(new EventDefinitionId(definition.Id), definition.Title, definition.Trigger, definition.Eligibility,
            definition.Choices.Select(choice => new EventChoice(choice.Id, choice.Label,
                choice.Effects.Select(effect => new EventEffect(effect.Kind, effect.TrustDelta, effect.AffinityDelta,
                    effect.ConfidenceDelta, effect.FinancialDelta, effect.Days)).ToList())
            {
                RequiresCorroboratedTopic = choice.RequiresCorroboratedTopic
            }).ToList(), definition.Repeatable);

    private sealed record CampaignSnapshot
    {
        public int FormatVersion { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<OfficialMail>? OfficialLetters { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<MotifReview>? MotifReviews { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public HarbourLease? NorthportLease {get;init;}
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public PortRegistration[]? PortRegistrations {get;init;}
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public HarbourCharter? Harbour { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public PortDistrict[]? PortDistricts { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public DateOnly? SectionsPausedOn { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<SectionPrint>? SectionPrints { get; init; }
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public SupporterSandbox? Sandbox { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public CircuitOrigin? CircuitOrigin { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public CircuitLink? LinkedCircuit { get; init; }
        public DateOnly CurrentDate { get; init; }
        public int RandomSeed { get; init; }
        public long? IdentifierSequence { get; init; }
        public Guid? SelectedOrganizationId { get; init; }
        public List<ClubSnapshot> Clubs { get; init; } = new();
        public List<CountrySnapshot>? Countries { get; init; }
        public List<CitySnapshot>? Cities { get; init; }
        public List<VenueSnapshot>? Venues { get; init; }
        public List<InternationalProgramSnapshot>? InternationalPrograms { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<FanzineIssue>? FanzineIssues { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<GoodsRun>? GoodsRuns { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<GroupMark>? GroupMarks { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public PressWire? Wire { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<WorkshopEntry>? WorkshopProjects { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<HeadquartersDecision>? HeadquartersDecisions { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<HeadquartersCharge>? HeadquartersCharges { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<HeadquartersImprovement>? HeadquartersImprovements { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public PrintResidency? PrintStay { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<PrintLesson>? PrintLessons { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<GuestShow>? GuestShows { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<AssociationUnion>? Unions { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<ProgrammeOrder>? ProgrammeOrders { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<StandSchool>? StandSchools { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<FoodCall>? FoodCalls { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public DepotPantry? Pantry { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<StandDebate>? StandDebates { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<StandRelief>? StandBreaks { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public MillhavenArchive? ArchiveRequest { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public MillhavenDesk? ReadingDesk { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<MillhavenLetter>? MillhavenLetters { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public HarbourReturn? Homecoming { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public NorhavenRegister? NorthernFile { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public NationsCup? Nations { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public InterruptedSeason? Interruption { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<VolunteerEvening>? VolunteerEvenings { get; init; }
        public List<StandMinute>? StandMinutes { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<ArchiveLetter>? ArchiveLetters { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<ArchiveVisit>? ArchiveVisits { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<YearbookImprint>? Imprints { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<TwinEdition>? TwinEditions { get; init; }
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
        public List<LetterVote>? LetterVotes {get;init;}
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
        public List<HomeMandate>? HomeMandates {get;init;}
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<CoastAgreement>? CoastAgreements { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<NationalInstitutionalProfile>? CivicLife { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ReadingRoom? NorthRoom { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public SupporterTrust? ClubTrust { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<SeasonNote>? SeasonNotes { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public CampaignOpening? Opening { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public GroundTransfer? OldEnd { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<ClubTransition>? ClubTransitions { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<EconomicCrisis>? EconomicCrises { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public PersonalCareer? PersonalCareer { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<GuestSector>? GuestSectors { get; init; }
        public List<OrganizationSnapshot> Organizations { get; init; } = new();
        public List<CharacterSnapshot> Characters { get; init; } = new();
        public List<FixtureSnapshot> Fixtures { get; init; } = new();
        public List<RelationshipSnapshot> Relationships { get; init; } = new();
        public List<MemorySnapshot> Memories { get; init; } = new();
        public List<HistorySnapshot> History { get; init; } = new();
        public List<TransactionSnapshot> Transactions { get; init; } = new();
        public List<EventDefinitionSnapshot> EventDefinitions { get; init; } = new();
        public List<TriggeredEventSnapshot> TriggeredEvents { get; init; } = new();
        public List<MatchdayPlanSnapshot>? MatchdayPlans { get; init; }
        public List<SeasonSnapshot>? Seasons { get; init; }
        public List<ChoreographySnapshot>? Choreographies { get; init; }
        public List<StandDesignSnapshot>? StandDesigns { get; init; }
        public List<BannerSnapshot>? Banners { get; init; }
        public List<PassportStampSnapshot>? PassportStamps { get; init; }
        public List<ChantPlanSnapshot>? ChantPlans { get; init; }
        public List<CommunityEventSnapshot>? CommunityEvents { get; init; }
        public List<CollectibleSnapshot>? Collectibles { get; init; }
        public List<PlayerTierSnapshot>? PlayerTierEntries { get; init; }
        public List<ChoreographyProposalSnapshot>? ChoreographyProposals { get; init; }
        public List<OrganizationRelationshipSnapshot>? OrganizationRelationships { get; init; }
        public List<RelationshipFactSnapshot>? RelationshipFacts { get; init; }
        public List<HiddenMotiveSnapshot>? HiddenMotives { get; init; }
        public List<InformationLeadSnapshot>? InformationLeads { get; init; }
        public List<KnowledgeClaimSnapshot>? KnowledgeClaims { get; init; }
        public List<SupporterBackgroundSnapshot>? SupporterBackgrounds { get; init; }
        public List<CharacterBeliefSnapshot>? CharacterBeliefs { get; init; }
        public List<CandidacySnapshot>? MembershipCandidacies { get; init; }
        public List<PolicyDisputeSnapshot>? PolicyDisputes { get; init; }
        public List<LeadershipDecisionSnapshot>? LeadershipDecisions { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<CharterMotion>? CharterMotions { get; init; }
        public List<RegionalBranchSnapshot>? RegionalBranches { get; init; }
        public List<FoundingAttemptSnapshot>? BranchFoundingAttempts { get; init; }
        public List<RestrictedFundSnapshot>? RestrictedFunds { get; init; }
        public List<ExpensePaymentSnapshot>? ExpensePayments { get; init; }
        public List<FinancialReviewSnapshot>? FinancialReviews { get; init; }
    }

    private sealed record AutonomyChangeSnapshot(DateOnly On, BranchAutonomy From, BranchAutonomy To, Guid HistoryId);
    private sealed record RedesignationRequestSnapshot(DateOnly On, Guid FundId, string FromPurposeId, string ToPurposeId, bool Granted, int Consent, int Required,
        List<Guid> Withheld, Guid HistoryId);
    private sealed record IndependenceAttemptSnapshot(DateOnly On, AllocationSettlement Settlement, int LocalSupport, int LocalRequired, Guid HistoryId);
    private sealed record BranchSplitSnapshot(DateOnly On, SplitKind Kind, AllocationSettlement Settlement, string FormerName, int LocalSupport, int LocalRequired,
        int ParentConsent, int ParentRequired, decimal SettledAmount, Guid? ObligationId, Guid HistoryId);
    private sealed record RegionalBranchSnapshot(Guid Id, Guid ParentId, Guid BranchOrganizationId, string SiteId, string Locality, string? Venue, DateOnly FoundedOn,
        Guid FoundingHistoryId, BranchAutonomy Autonomy, List<AutonomyChangeSnapshot>? AutonomyChanges, List<RedesignationRequestSnapshot>? Requests,
        List<IndependenceAttemptSnapshot>? FailedIndependence, BranchSplitSnapshot? Split, DataProvenance? Provenance);
    private sealed record FoundingAttemptSnapshot(Guid ParentId, string SiteId, Guid LocalLeaderId, BranchAutonomy Autonomy, DateOnly On, int Founders,
        int FoundersRequired, int Consent, int Required, Guid HistoryId);
    private sealed record FundMovementSnapshot(DateOnly On, FundMovementKind Kind, decimal Amount, string? Description, Guid TransactionId, Guid HistoryId,
        string? ExpenseId, string? FundingPurposeId);
    private sealed record FundRedesignationSnapshot(DateOnly On, string FromPurposeId, string ToPurposeId, Guid HistoryId);
    private sealed record RestrictedFundSnapshot(Guid Id, Guid HolderId, string PurposeId, FundSource Source, Guid? GrantorId, DateOnly CreatedOn,
        List<FundMovementSnapshot>? Movements, List<FundRedesignationSnapshot>? Redesignations, DateOnly? ClosedOn);
    private sealed record ExpensePaymentSnapshot(Guid OrganizationId, string ExpenseId, DateOnly PaidOn, decimal Amount, PaymentSource Source, Guid? FundId,
        bool OffPurpose, Guid TransactionId, Guid HistoryId);
    private sealed record ReviewFindingSnapshot(Guid FundId, Guid HolderId, Guid TransactionId, decimal Amount, bool Established);
    private sealed record FinancialReviewSnapshot(Guid Id, Guid ReviewerId, DateOnly On, Guid? TreasurerId, List<ReviewFindingSnapshot>? Findings, Guid HistoryId,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        ReviewMandate? Mandate);

    private sealed record SupporterBackgroundSnapshot(Guid CharacterId, RecruitmentSource Source, string PublicRecord, string StatedMotivation,
        List<BackgroundTieSnapshot> Ties, DataProvenance? Provenance);
    private sealed record BackgroundTieSnapshot(Guid From, Guid To, int Trust, int Affinity, bool IsKnown);
    private sealed record CharacterBeliefSnapshot(Guid CharacterId, BeliefDimension Dimension, int Value, bool IsDeclared, DataProvenance? Provenance);
    /// <summary>A member's recorded answer or act on a bid: a recommendation, a refusal, or the waiving leader.</summary>
    private sealed record RecommendationSnapshot(Guid CharacterId, DateOnly On, Guid HistoryId);
    private sealed record CandidacySnapshot(Guid Id, Guid OrganizationId, Guid CharacterId, DateOnly NominatedOn, Guid NominationHistoryId,
        RecommendationSnapshot? Recommendation, List<RecommendationSnapshot> Refusals, RecommendationSnapshot? Waiver, CandidacyStatus Status,
        AdmissionRoute? AdmittedBy, DateOnly? ResolvedOn, Guid? ResolutionHistoryId,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        bool NominatedByNpc = false,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        AdmissionArticle? Article = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        HomeReference? Home = null);
    private sealed record DeclaredStanceSnapshot(Guid CharacterId, PolicyPosition Position, DateOnly DeclaredOn);
    private sealed record PolicyDisputeSnapshot(Guid Id, Guid OrganizationId, string PolicyId, string Title, BeliefDimension Dimension, bool ForWhenPositive,
        string ForLabel, string AgainstLabel, string ForPrinciple, string AgainstPrinciple, DateOnly RaisedOn, Guid RaisedHistoryId,
        List<DeclaredStanceSnapshot> DeclaredStances, DateOnly? LastConsultedOn, PolicyDisputeStatus Status, PolicyPosition? SettledPosition,
        DateOnly? SettledOn, Guid? SettledHistoryId)
    {
        [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
        public StandPetition? Petition {get;init;}
    }
    private sealed record LeadershipTermsSnapshot(Guid CandidateId, PolicyPosition? PolicyCommitment, Guid? RoleOfferedTo);
    private sealed record LeadershipAttemptSnapshot(DateOnly On, LeadershipTermsSnapshot Terms, int ConsentWeight, int RequiredWeight, int TotalWeight,
        List<Guid> Withheld, Guid HistoryId);
    private sealed record LeadershipBallotSnapshot(Guid VoterId, Guid? ChoiceId, int Weight);
    private sealed record LeadershipDisagreementSnapshot(Guid CharacterId, string Reason, bool Voiced);
    private sealed record LeadershipOutcomeSnapshot(LeadershipOutcomeKind Kind, Guid LeaderId, LeadershipApproach Approach, GovernanceKind Governance,
        int Legitimacy, List<LeadershipBallotSnapshot> Ballots, LeadershipTermsSnapshot? Terms, List<LeadershipDisagreementSnapshot> Disagreements,
        DateOnly ConcludedOn, Guid HistoryId, Guid? SuccessionHistoryId)
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ElectionSheet? Election { get; init; }
    }
    private sealed record LeadershipDecisionSnapshot(Guid Id, Guid OrganizationId, DateOnly OpenedOn, LeadershipDecisionCause Cause, Guid OpenedHistoryId,
        Guid? IncumbentAtOpening, Guid? ChallengerId, Guid? DisputeId, List<LeadershipAttemptSnapshot> FailedAttempts, LeadershipOutcomeSnapshot? Outcome);

    private sealed record RelationshipFactSnapshot(Guid Id, RelationshipFactKind Kind, Guid From, Guid? To, string Description, DateOnly RecordedOn,
        FactVisibility Visibility, decimal Amount, DateOnly? DueOn, int Severity, Guid? SourceHistoryId, DateOnly? ResolvedOn, DateOnly? DefaultedOn,
        DataProvenance? Provenance);
    private sealed record HiddenMotiveSnapshot(Guid Id, Guid HolderId, Guid OrganizationId, MotiveKind Kind, string PublicStance, string PrivateReality,
        DateOnly Since, DateOnly? EndedOn, DataProvenance? Provenance);
    private sealed record InformationLeadSnapshot(Guid Id, Guid SubjectId, ClaimTopic Topic, string Statement, LeadBasisKind Basis, Guid? BasisId,
        Guid SourceId, string SourceChannel, Guid SecondSourceId, string SecondSourceChannel, int Order, int ImpliedTrust, int ImpliedReliability,
        int ImpliedAffinity, DataProvenance? Provenance);
    private sealed record KnowledgeClaimSnapshot(Guid Id, Guid ObserverId, Guid SubjectId, Guid LeadId, ClaimTopic Topic, string Statement,
        DateOnly LearnedOn, ClaimStatus Status, List<ClaimEvidenceSnapshot> Evidence);
    private sealed record ClaimEvidenceSnapshot(DateOnly On, EvidenceMethod Method, EvidenceFinding Finding, Guid? SourceId, string Summary, Guid HistoryId);

    private sealed record ChoreographySnapshot(Guid Id, Guid OrganizationId, Guid FixtureId, string LayoutId, string? LayoutLabel,
        List<string> Pattern, int MinimumParticipants, decimal Cost, DateOnly ConfirmedOn, Guid TransactionId, Guid ConfirmationHistoryId,
        ChoreographyPartnerSnapshot? Partner, ChoreographyOutcomeSnapshot? Outcome, DesignTermsSnapshot? Design = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ChoreographyCancellationSnapshot? Cancellation = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] StandEdition? Edition = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SecondSectorPrint? SecondSector = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DisplayRevision? FollowUp = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ClubMaterials? ClubPayment = null);
    private sealed record ChoreographyCancellationSnapshot(DateOnly CancelledOn, string Reason, Guid HistoryId);
    private sealed record ChoreographyPartnerSnapshot(Guid OrganizationId, Guid ProposalId, decimal Cost, Guid TransactionId);
    private sealed record ChoreographyOutcomeSnapshot(DateOnly ResolvedOn, ChoreographyResult Result, List<Guid> OrganizerParticipantIds,
        List<Guid> PartnerParticipantIds, Guid HistoryId, Guid? RelationshipHistoryId, int? Quality = null);
    private sealed record ChoreographyProposalSnapshot(Guid Id, Guid FixtureId, Guid ProposerId, Guid PartnerId, string LayoutId,
        decimal ProposerCost, decimal PartnerCost, DateOnly ProposedOn, ProposalResponse Response, string? DeclineReason, Guid HistoryId,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] EventId? Reference=null);
    private sealed record OrganizationRelationshipSnapshot(Guid From, Guid To, int Trust, int Affinity, int Reliability,
        DateOnly? LastChangedOn, Guid? LastHistoryId);

    private sealed record ClubSnapshot(Guid Id, string Name, string City, DataProvenance? Provenance = null, string? Ground = null, Guid? HomeVenueId = null);
    private sealed record OrganizationSnapshot(Guid Id, string Name, Guid ClubId, decimal Cash, GovernanceKind Governance,
        Dictionary<Guid, MembershipStatus> Members, List<string>? Principles = null, Guid? LeaderId = null, int? LeadershipConfidence = null,
        DataProvenance? Provenance = null, string? Locality = null, string? Seat = null);
    private sealed record CharacterSnapshot(Guid Id, string Name, DateOnly BirthDate, Guid ClubAffinityId, List<CharacterSkill>? Skills = null,
        DataProvenance? Provenance = null, string? Locality = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateOnly? SteppedBackOn = null);
    private sealed record FixtureSnapshot(Guid Id, Guid HomeClubId, Guid AwayClubId, DateOnly Date, MatchResultSnapshot? Result,
        DataProvenance? Provenance = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] FootballFixtureKind Kind = FootballFixtureKind.Club,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? VenueId = null);
    private sealed record MatchResultSnapshot(int HomeGoals, int AwayGoals);
    private sealed record RelationshipSnapshot(Guid From, Guid To, int Trust, int Affinity, bool IsKnown);
    private sealed record MemorySnapshot(Guid Id, Guid CharacterId, DateOnly Date, Guid HistoricalEventId, string Summary, int Significance, bool IsKnown);
    private sealed record HistorySnapshot(Guid Id, DateOnly Date, string Type, string Description, List<Guid> RelatedEntityIds,
        DataProvenance? Provenance = null, List<Guid>? RestrictedTo = null,
        [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] MeetingResponse? Response=null);
    private sealed record TransactionSnapshot(Guid Id, DateOnly Date, decimal Amount, string Source, string Destination, string Category);
    private sealed record EventDefinitionSnapshot(string Id, string Title, EventTriggerKind Trigger, EventEligibilityKind Eligibility,
        List<EventChoiceSnapshot> Choices, bool Repeatable);
    private sealed record EventChoiceSnapshot(string Id, string Label, List<EventEffectSnapshot> Effects, ClaimTopic? RequiresCorroboratedTopic = null);
    private sealed record EventEffectSnapshot(EventEffectKind Kind, int TrustDelta, int AffinityDelta, int ConfidenceDelta, decimal FinancialDelta,
        int Days = 0);
    private sealed record TriggeredEventSnapshot(Guid Id, string DefinitionId, Guid OrganizationId, DateOnly TriggeredOn,
        Guid TriggeringHistoryId, List<Guid> EligibleCharacterIds, string? SelectedChoiceId, DateOnly? ResolvedOn,
        Guid? CounterpartOrganizationId = null);
    private sealed record MatchdayPlanSnapshot(Guid Id, Guid OrganizationId, Guid FixtureId, string OptionId, MatchdayVenue Venue,
        decimal Cost, int? Capacity, DateOnly ConfirmedOn, Guid TransactionId, Guid ConfirmationHistoryId, MatchdayOutcomeSnapshot? Outcome,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] MatchdayCancellationSnapshot? Cancellation = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] HomeAppeal? AdmissionVote = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SectionSwap? Place = null);
    private sealed record MatchdayCancellationSnapshot(DateOnly CancelledOn, decimal Refund, Guid? RefundTransactionId, Guid HistoryId);
    private sealed record SeasonSnapshot(Guid Id, Guid CompetitionId, string CompetitionName, string Name, List<Guid> ParticipantClubIds,
        List<Guid> FixtureIds, DataProvenance? Provenance, DateOnly? CompletedOn, Guid? CompletionHistoryId);
    private sealed record MatchdayOutcomeSnapshot(DateOnly ResolvedOn, int EligibleRoster, List<Guid> AttendeeIds, List<Guid> LeftBehindIds,
        Guid HistoryId);
}
