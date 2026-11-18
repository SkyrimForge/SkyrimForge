// Offsets in SkyrimVR.exe 1.4.15 of identifiers CommonLib resolves and version-1-4-15-0.csv lacks, sorted by identifier.
// Two functions are equal if their instructions are, apart from RIP-relative displacements and the targets of branches that leave the function.
// A function with no unwind entry is recognized by its start on a 16-byte boundary after int3 padding.
// A unique pair is two equal functions, one in each executable, whose instructions occur once in each. A matched pair is a unique pair or two equal functions
// the CSV or this file places. Unique pairs and the functions the CSV and this file place are anchors,
// and the nearest anchors before and after a function in SkyrimSE.exe 1.5.97 bound its range in SkyrimVR.exe. No entry's offset is one the CSV gives.
// An unmarked entry is the only function in range equal to the identifier's, whose instructions occur once in each executable.
// An entry marked (position) is the only function in range equal to the identifier's, whose instructions other functions also have. At least two matched pairs
// map each target of the identifier's function to the entry's corresponding target, or, with no targets, each executable has as many equal functions and their order gives it.
// An entry marked (call) starts a function in range, and every matched pair whose SkyrimSE.exe function calls or jumps to the identifier's function targets it there.
// An entry marked (data) is the offset every matched pair addresses where its SkyrimSE.exe function addresses the identifier's data. Two or more pairs address it,
// or one does and the nearest data already placed within 0x100 bytes lies at the same distance from it in both executables.
{ 11437, 0x117C80 },    // ExtraDataList::ExtraDataList
{ 11438, 0x117CC0 },    // ExtraDataList::~ExtraDataList
{ 11452, 0x11D220 },    // ExtraDataList::IsInventoryStackable (call)
{ 11647, 0x128BA0 },    // ExtraDataList::SetActivateParent
{ 11651, 0x129010 },    // ExtraDataList::AddActivateRefChild
{ 11851, 0x133800 },    // ExtraDataList::SetStartingPosition
{ 11865, 0x1341D0 },    // ExtraDataList::GetObjectHealth
{ 14055, 0x193030 },    // TESBoundObject::GetDestructibleForm (call)
{ 14261, 0x19C3B0 },    // TESActorBaseData::SetFlagBit
{ 14390, 0x19FDA0 },    // TESContainer::CollectUniqueInventoryObjects
{ 15029, 0x1BD040 },    // BGSDecalManager::ApplyDecal
{ 15073, 0x1C02B0 },    // hkpAllRayHitTempCollector::Reset (position)
{ 15760, 0x1E7510 },    // InventoryEntryData::GetFavoriteExtraList
{ 15789, 0x1E8AE0 },    // InventoryEntryData::SetWorn
{ 15797, 0x1E9590 },    // InventoryEntryData::NormalizeAndCountNonStackableExtraLists
{ 15866, 0x1F7250 },    // InventoryChanges::GetInventoryItemAt
{ 16021, 0x2018C0 },    // BSIStream::DecompressLipData
{ 18183, 0x25DCF0 },    // ImageSpaceModifierInstanceForm::SetTarget
{ 19110, 0x297310 },    // TESObjectREFR::AddLockChange
{ 19325, 0x2A5DD0 },    // TESObjectREFR::GetRotationMatrix
{ 20103, 0x2C8620 },    // TESWorldSpace::GetMaxHeightAt
{ 20262, 0x2CF630 },    // BGSCameraShot::Play
{ 20263, 0x2CFA40 },    // BGSCameraShot::IsValid
{ 20264, 0x2CFA90 },    // BGSCameraShot::ReleaseNodes
{ 20265, 0x2CFBE0 },    // BGSCameraShot::SetLocationNode (call)
{ 20266, 0x2CFE00 },    // BGSCameraShot::SetTargetNode (call)
{ 20267, 0x2D0040 },    // BGSCameraShot::Update (call)
{ 24509, 0x382480 },    // TESQuest::UpdateCurrentInstanceGlobal
{ 24549, 0x388850 },    // TESQuest::GetJournalTextForInstance
{ 24816, 0x3935B0 },    // TESQuestTarget::GetTrackingRef
{ 25083, 0x3A3000 },    // TESTopicInfo::GetResponseList
{ 25416, 0x3B0F40 },    // LoadedAreaBound::Clear
{ 25801, 0x3CBE50 },    // Sun::UpdateOcclusionQueries
{ 26468, 0x3EBD30 },    // Actor::ChangeHeadPart
{ 26509, 0x3EE610 },    // BSTreeNode::ComputeTreeLODBlend (call)
{ 26718, 0x3F7770 },    // BGSAttackData::Ctor
{ 29832, 0x483780 },    // Pathing::FindClosestPointOnNavmesh
{ 29866, 0x486B80 },    // Pathing::GetPathingCell
{ 30737, 0x4B13D0 },    // BGSDistantObjectBlock::Ctor (call)
{ 30739, 0x4B1760 },    // BGSDistantObjectBlock::Detach (call)
{ 30741, 0x4B1870 },    // BGSDistantObjectBlock::Attach (call)
{ 30826, 0x4B7050 },    // BGSDistantTreeBlock::Ctor
{ 30830, 0x4B7490 },    // BGSDistantTreeBlock::Detach (call)
{ 30832, 0x4B76E0 },    // BGSDistantTreeBlock::Attach (call)
{ 30932, 0x4BD570 },    // BGSTerrainChunk::Ctor (call)
{ 30933, 0x4BD880 },    // BGSTerrainChunk::Dtor
{ 31017, 0x4C2A30 },    // BGSTerrainManager::Update (call)
{ 31018, 0x4C2E70 },    // BGSTerrainManager::GetLODLandRootForLevel
{ 31026, 0x4C3260 },    // BGSTerrainManager::UnloadAll
{ 31230, 0x4CCB50 },    // BGSAutoWater::GeneratePlaceableWaterForCell (call)
{ 31235, 0x4CD480 },    // BGSAutoWater::GenerateMultibounds
{ 31301, 0x4D10C0 },    // BGSWaterUpdateI::SetContext (position)
{ 31302, 0x4D10D0 },    // BGSWaterUpdateI::SetDisabled
{ 31303, 0x4D10F0 },    // BGSWaterUpdateI::Unlink
{ 31306, 0x4D12B0 },    // BGSWaterUpdateI::UpdateCameraInWater
{ 31307, 0x4D12F0 },    // BGSWaterUpdateI::Link
{ 31309, 0x4D1570 },    // bhkPlaceableWater::CheckPenetrations
{ 31311, 0x4D1890 },    // BGSWaterUpdateI::AddOverlappingCollidable (call)
{ 31312, 0x4D1B40 },    // BGSWaterUpdateI::RemoveOverlappingCollidable (call)
{ 31313, 0x4D1D80 },    // bhkPlaceableWater::NotifyCollidableEntered
{ 31314, 0x4D1D90 },    // bhkPlaceableWater::NotifyCollidableExited
{ 31316, 0x4D1E90 },    // bhkPlaceableWater::GetTransform
{ 31317, 0x4D1ED0 },    // bhkPlaceableWater::IsActive (position)
{ 31318, 0x4D1F00 },    // bhkPlaceableWater::RefreshOverlaps
{ 31319, 0x4D1FC0 },    // bhkPlaceableWater::Update
{ 31321, 0x4D2050 },    // bhkWaterfall::AddOverlappingCollidable (position)
{ 31322, 0x4D2070 },    // bhkWaterfall::RemoveOverlappingCollidable (position)
{ 31323, 0x4D2090 },    // bhkWaterfall::IsActive (position)
{ 31324, 0x4D20C0 },    // bhkWaterfall::Update
{ 31341, 0x4D3060 },    // bshkAutoWater::GetTransform
{ 31342, 0x4D3080 },    // bshkAutoWater::IsActive
{ 31343, 0x4D30C0 },    // bshkAutoWater::Update
{ 31404, 0x4D86E0 },    // TESWaterSystem::AddLODWater
{ 31799, 0x4ED190 },    // AnimationClipDataSingleton::GetClipInformation
{ 31803, 0x4ED6C0 },    // AnimationClipDataSingleton::ClipData::GetEventTime
{ 31940, 0x4F58F0 },    // AnimationSystemUtils::GetClipInfoFromEvent
{ 31942, 0x4F5B30 },    // AnimationSystemUtils::GetClipInfo
{ 31944, 0x4F5D70 },    // AnimationSystemUtils::SumAnimationDataToTime
{ 31945, 0x4F5FA0 },    // AnimationSystemUtils::GetEventTime
{ 31946, 0x4F6080 },    // AnimationSystemUtils::GetAnimationEndTime
{ 31947, 0x4F61C0 },    // AnimationSystemUtils::GetAnimationMaxDuration
{ 31948, 0x4F6390 },    // AnimationSystemUtils::GetAnimationTranslation
{ 31950, 0x4F6B40 },    // AnimationSystemUtils::GetTranslationFromClipData
{ 31951, 0x4F6CA0 },    // AnimationSystemUtils::GetAnimationEndpoint
{ 32271, 0x504E70 },    // CheckCharacterCollision
{ 32426, 0x50C160 },    // CombatBehaviorStack::CheckBuffer
{ 32508, 0x50FBE0 },    // CombatController::CheckCombatArea
{ 32513, 0x50FF30 },    // CombatController::CheckStraightPath
{ 32551, 0x5118E0 },    // CombatBehaviorTreeManager::GetSingleton (call)
{ 34308, 0x56F8A0 },    // TESAudio::SetAcousticSpace
{ 34309, 0x56F9A0 },    // BGSAcousticSpace::Deactivate, TESAudio::ClearAcousticSpace (call)
{ 35265, 0x5A68F0 },    // BGSCreatedObjectManager::AddPotion
{ 35266, 0x5A69A0 },    // BGSCreatedObjectManager::AddPoison
{ 35268, 0x5A6B40 },    // BGSCreatedObjectManager::IncrementRef
{ 35269, 0x5A6DA0 },    // BGSCreatedObjectManager::DecrementRef
{ 35941, 0x5CBB10 },    // TaskQueueInterface::QueueActorKnockParalyze
{ 36236, 0x5D9060 },    // Actor::FightsInWater
{ 36238, 0x5D90B0 },    // Actor::CanFly
{ 36487, 0x5EB8F0 },    // Actor::IsMovementAnimationDriven
{ 36754, 0x605B10 },    // Actor::CalculateLOS
{ 36817, 0x609590 },    // Actor::IsOnWaterTriangle
{ 37608, 0x62E020 },    // Actor::StartCombat (call)
{ 38857, 0x6866B0 },    // AIProcess::KnockParalyze
{ 41277, 0x72CED0 },    // PlayerControls::RegisterHandler
{ 41278, 0x72D050 },    // PlayerControls::UnregisterHandler
{ 42826, 0x76D000 },    // HitData::Ctor
{ 43087, 0x782480 },    // VATS::SetMode (call)
{ 43090, 0x782CF0 },    // VATS::QueueCommand
{ 43094, 0x783160 },    // VATS::AdvanceCommand
{ 43235, 0x78B070 },    // CombatAnimation::Ctor (call)
{ 43236, 0x78B120 },    // CombatAnimation::Ctor (call)
{ 43237, 0x78B1D0 },    // CombatAnimation::Ctor
{ 43238, 0x78B240 },    // CombatAnimation::Check
{ 43239, 0x78B260 },    // CombatAnimation::Execute (position)
{ 43240, 0x78B270 },    // CombatAnimation::GetEventData
{ 43241, 0x78B2F0 },    // CombatAnimation::GetEventData
{ 43242, 0x78B3C0 },    // CombatAnimation::GetTranslation
{ 43243, 0x78B460 },    // CombatAnimation::GetEventTime
{ 43244, 0x78B4E0 },    // CombatAnimation::GetLength
{ 43245, 0x78B540 },    // CombatAnimation::Execute (call)
{ 43246, 0x78B630 },    // CombatAnimation::Execute (call)
{ 43247, 0x78B730 },    // CombatAnimation::LoadClipData
{ 43311, 0x78D200 },    // CombatBlackboardFlag::CombatBlackboardFlag
{ 43317, 0x78D810 },    // CombatBlackboardManager::AddMember
{ 43318, 0x78D8B0 },    // CombatBlackboardManager::GetFlag
{ 43319, 0x78D940 },    // CombatBlackboardManager::AddFlag
{ 43340, 0x78E1B0 },    // CombatBlackboardManager::GetSingleton (call)
{ 43628, 0x7A08A0 },    // CombatBehaviorEquipContext::CanEquipItem
{ 45660, 0x7D60C0 },    // CombatState::CheckShouldFlee
{ 45661, 0x7D61E0 },    // CombatState::CheckShouldHide
{ 45702, 0x7D7D40 },    // CombatTargetLocationSearch::CombatTargetLocationSearch
{ 46089, 0x7EC550 },    // CombatBehavior::CheckTargetChanged
{ 46090, 0x7EC5C0 },    // CombatBehavior::CreateChildThread
{ 46091, 0x7EC6C0 },    // CombatBehavior::StartChildThread
{ 46092, 0x7EC750 },    // CombatBehaviorNode::Validate
{ 46093, 0x7EC760 },    // CombatBehaviorBranch::Validate
{ 46096, 0x7EC900 },    // CombatBehaviorController::Start
{ 46097, 0x7EC9E0 },    // CombatBehaviorController::Update
{ 46098, 0x7ECBC0 },    // CombatBehaviorController::UpdateThread
{ 46099, 0x7ECC50 },    // CombatBehaviorController::Abort
{ 46100, 0x7ECD70 },    // CombatBehaviorController::AddThread
{ 46101, 0x7ECE80 },    // CombatBehaviorController::AddThreads
{ 46102, 0x7ED030 },    // CombatBehaviorController::QueueThread
{ 46103, 0x7ED100 },    // CombatBehaviorController::RemoveThread
{ 46104, 0x7ED190 },    // CombatBehaviorController::GetThread
{ 46105, 0x7ED1D0 },    // CombatBehaviorController::GetResource
{ 46106, 0x7ED2D0 },    // CombatBehaviorController::AddResource
{ 46107, 0x7ED360 },    // CombatBehaviorController::RemoveResource
{ 46110, 0x7EDAE0 },    // CombatBehaviorController::GetCurrentCombatState
{ 46111, 0x7EDB20 },    // CombatBehaviorController::GetCurrentCombatInventory
{ 46112, 0x7EDB60 },    // CombatBehaviorController::GetCurrentCombatGroup
{ 46113, 0x7EDBA0 },    // CombatBehaviorController::GetCurrentCombatController
{ 46114, 0x7EDBD0 },    // CombatBehaviorController::GetCurrentAttacker (position)
{ 46148, 0x7EEBA0 },    // CombatBehaviorSequence::Enter
{ 46151, 0x7EED00 },    // ChildSelectorBase::ValidateChildren
{ 46152, 0x7EED80 },    // NextChildSelector::SelectChild
{ 46153, 0x7EEDA0 },    // PriorityChildSelector::SelectChild
{ 46155, 0x7EEE40 },    // RandomValueChildSelector::SelectChild
{ 46159, 0x7EF040 },    // WeightedRandomChildSelector::SelectChild
{ 46163, 0x7EF290 },    // ValueChildSelector::SelectChild
{ 46164, 0x7EF310 },    // ValueChildSelector::Validate
{ 46165, 0x7EF3D0 },    // ConditionalChildSelector::SelectChild
{ 46168, 0x7EF500 },    // CombatBehaviorParallel::Enter
{ 46169, 0x7EF640 },    // CombatBehaviorParallel::Update
{ 46170, 0x7EF7C0 },    // CombatBehaviorParallel::Abort
{ 46173, 0x7EFAA0 },    // CombatBehaviorSpawnParallel::Enter
{ 46176, 0x7EFC60 },    // CombatBehaviorDynamicConditionalNode::CombatBehaviorDynamicConditionalNode
{ 46178, 0x7EFCD0 },    // CombatBehaviorDynamicConditionalNode::Enter
{ 46179, 0x7EFD50 },    // CombatBehaviorDynamicConditionalNode::Update
{ 46180, 0x7EFE50 },    // CombatBehaviorDynamicConditionalNode::Abort
{ 46183, 0x7EFFD0 },    // CombatBehaviorDynamicConditionalNode::Validate
{ 46184, 0x7F0040 },    // CombatBehaviorRepeat::Update
{ 46187, 0x7F0210 },    // CombatBehaviorIdle::CombatBehaviorIdle
{ 46190, 0x7F0290 },    // CombatBehaviorPause::Enter
{ 46198, 0x7F06F0 },    // CombatBehaviorResource::CombatBehaviorResource
{ 46200, 0x7F0860 },    // CombatBehaviorResource::AcquireResource
{ 46201, 0x7F09C0 },    // CombatBehaviorResource::ReleaseResource
{ 46202, 0x7F0AD0 },    // CombatBehaviorResource::ForceAcquireResource
{ 46203, 0x7F0B10 },    // CombatBehaviorResource::ClearOwner
{ 46206, 0x7F0F50 },    // CombatBehaviorAcquireResource::CombatBehaviorAcquireResource (position)
{ 46207, 0x7F0F70 },    // CombatBehaviorAcquireResource::CombatBehaviorAcquireResource
{ 46209, 0x7F1050 },    // CombatBehaviorAcquireResource::Enter
{ 46210, 0x7F10F0 },    // CombatBehaviorAcquireResource::Update
{ 46211, 0x7F1210 },    // CombatBehaviorAcquireResource::Exit
{ 46212, 0x7F1240 },    // CombatBehaviorAcquireResource::Abort
{ 46226, 0x7F1920 },    // CombatBehaviorThread::CombatBehaviorThread
{ 46227, 0x7F1A20 },    // CombatBehaviorThread::~CombatBehaviorThread
{ 46228, 0x7F1B50 },    // CombatBehaviorThread::Update
{ 46230, 0x7F1D70 },    // CombatBehaviorThread::Descend
{ 46231, 0x7F1DA0 },    // CombatBehaviorThread::Descend
{ 46232, 0x7F1DC0 },    // CombatBehaviorThread::GetInitialUpdate
{ 46233, 0x7F1DF0 },    // CombatBehaviorThread::GetAscendingUpdate
{ 46234, 0x7F1E20 },    // CombatBehaviorThread::CheckParent
{ 46235, 0x7F1E50 },    // CombatBehaviorThread::CheckRelated
{ 46236, 0x7F1EB0 },    // CombatBehaviorThread::Resume
{ 46237, 0x7F1EE0 },    // CombatBehaviorThread::Abort
{ 46238, 0x7F1F80 },    // CombatBehaviorThread::Suspend
{ 46239, 0x7F1FE0 },    // CombatBehaviorThread::Unsuspend
{ 46243, 0x7F2160 },    // CombatBehaviorThread::SetAborted
{ 46251, 0x7F2850 },    // CombatBehaviorThread::AddChildThread
{ 46256, 0x7F2A80 },    // CombatBehaviorTree::TreeBuilder::operator[]
{ 46257, 0x7F2AB0 },    // CombatBehaviorTree::TreeBuilder::GetNode
{ 46258, 0x7F2AC0 },    // CombatBehaviorTree::CombatBehaviorTree
{ 46262, 0x7F2BE0 },    // CombatBehaviorTree::CreateLink
{ 46263, 0x7F2CA0 },    // CombatBehaviorTree::CreateTree
{ 46266, 0x7F2F40 },    // CombatBehaviorTree::TreeBuilder::TreeBuilder
{ 46271, 0x7F30D0 },    // CombatBehaviorTreeManager::RegisterBehaviorTree
{ 46272, 0x7F31C0 },    // CombatBehaviorTreeManager::FindTree (position)
{ 46273, 0x7F3250 },    // CombatBehaviorTreeManager::FindRootNode
{ 46274, 0x7F32F0 },    // CombatBehaviorTreeManager::Init
{ 46275, 0x7F3360 },    // CombatBehaviorTreeManager::InitializeTrees
{ 46306, 0x7F4160 },    // CombatBehaviorTreeNode::FindChild
{ 46307, 0x7F41A0 },    // CombatBehaviorTreeNode::FindChildIndex
{ 46323, 0x7F4350 },    // CombatBehaviorTreeRootNode::Enter
{ 46324, 0x7F43B0 },    // CombatBehaviorTreeRootNode::Update
{ 46326, 0x7F43F0 },    // CombatBehaviorTreeRootNode::Validate
{ 46328, 0x7F4420 },    // CombatBehaviorTreeRootNode::LoadGame
{ 46330, 0x7F4480 },    // CombatBehaviorTreeLinkNode::Enter
{ 46331, 0x7F44F0 },    // CombatBehaviorTreeLinkNode::Validate
{ 46338, 0x7F4820 },    // CombatAcquireItem::IsValid
{ 46341, 0x7F49E0 },    // CombatBehaviorContextAcquireWeapon::Enter
{ 46342, 0x7F4C50 },    // CombatBehaviorContextAcquireWeapon::Exit
{ 46350, 0x7F5E20 },    // CombatBehaviorAcquireItem::Update
{ 46417, 0x7F84F0 },    // CombatBehaviorAccessors::Fail
{ 46531, 0x7FBAE0 },    // CombatBehaviorThread::GetChildIndex
{ 46589, 0x7FC8E0 },    // CombatBehaviorContextDodgeThreat::CheckShouldDodge
{ 46590, 0x7FCA90 },    // CombatBehaviorDodgeThreat::Enter
{ 46591, 0x7FD530 },    // CombatBehaviorDodgeThreat::Update
{ 46592, 0x7FD740 },    // CombatBehaviorDodgeThreat::Exit
{ 46627, 0x7FE750 },    // CombatBehaviorContextBlock::CheckStopBlocking
{ 46628, 0x7FE950 },    // CombatBehaviorBlockAttack::Enter
{ 46629, 0x7FEC50 },    // CombatBehaviorBlockAttack::Update
{ 46630, 0x7FEDF0 },    // CombatBehaviorBlockAttack::Exit (position)
{ 46633, 0x7FEF50 },    // CombatBehaviorBlock::Enter
{ 46634, 0x7FF230 },    // CombatBehaviorBlock::Update
{ 46635, 0x7FF4F0 },    // CombatBehaviorBlock::Exit (position)
{ 46695, 0x800EF0 },    // CombatBehaviorContextCloseMovement::Enter (position)
{ 46696, 0x800FD0 },    // CombatBehaviorContextCloseMovement::CheckOutOfRange
{ 46697, 0x801210 },    // CombatBehaviorContextCloseMovement::CheckOutOfPosition
{ 46698, 0x8013E0 },    // CombatBehaviorContextCloseMovement::CheckShouldStop
{ 46699, 0x8015F0 },    // CombatBehaviorContextCloseMovement::CheckShouldFallbackToRanged
{ 46700, 0x801660 },    // CombatBehaviorContextCloseMovement::SetTargetLocation (position)
{ 46703, 0x801780 },    // CombatBehaviorAdvance::Enter
{ 46704, 0x801CD0 },    // CombatBehaviorAdvance::Update
{ 46708, 0x802080 },    // CombatBehaviorReposition::Enter
{ 46709, 0x802290 },    // CombatBehaviorSurround::Enter
{ 46710, 0x802610 },    // CombatBehaviorSurround::Update (position)
{ 46716, 0x802EE0 },    // CombatBehaviorFallbackToRanged::Enter
{ 46717, 0x803210 },    // CombatBehaviorFallbackToRanged::Update
{ 46721, 0x803C40 },    // CombatBehaviorCircle::Update
{ 46725, 0x804380 },    // CombatBehaviorBackoff::Update
{ 46728, 0x804600 },    // CombatBehaviorCircleDistant::Enter
{ 46729, 0x804A10 },    // CombatBehaviorCircleDistant::Update (position)
{ 46951, 0x80B6C0 },    // CombatBehaviorEquipContext::CheckEquipmentChanged
{ 46952, 0x80B7F0 },    // CombatBehaviorEquipContext::EquipItem
{ 47089, 0x811300 },    // AITimer::QTimer (position)
{ 47118, 0x811E60 },    // CombatBehaviorContextFlankingMovement::CheckShouldStalk
{ 47404, 0x81DB30 },    // CombatBehaviorContextFlee::CheckShouldFlee
{ 47405, 0x81DCF0 },    // CombatBehaviorContextFlee::StartFlee
{ 48023, 0x833370 },    // CombatGroup::IsSearching
{ 48026, 0x833420 },    // CombatState::QTargetLost
{ 48035, 0x8335B0 },    // CombatBehaviorContextMagic::CombatBehaviorContextMagic
{ 48047, 0x834240 },    // CombatBehaviorContextMagic::CalcCastMagicChance
{ 48048, 0x834280 },    // CombatBehaviorContextMagic::CalcDualCastMagicChance
{ 48141, 0x838060 },    // CombatBehaviorContextMelee::CheckAttackRange
{ 48142, 0x838230 },    // CombatBehaviorContextMelee::FinishedAttack
{ 48145, 0x838520 },    // CombatBehaviorContextMelee::GatherAttackData
{ 48146, 0x8388B0 },    // CombatBehaviorContextMelee::CalculateAnimationData
{ 48460, 0x842FB0 },    // Actor::IsEssentialDown
{ 48461, 0x842FD0 },    // Actor::IsInBleedout
{ 48463, 0x843000 },    // CombatInventory::QRawMaxRange
{ 48467, 0x843210 },    // CombatBehaviorContextRangedMovement::CheckOutOfRange
{ 48806, 0x850410 },    // CombatBehaviorContextShout::CalcCastMagicChance
{ 49011, 0x857890 },    // CombatPath::Update (call)
{ 49013, 0x857AE0 },    // CombatPath::Start (call)
{ 49022, 0x858380 },    // CombatPath::SetAccelerationDecelerationMult
{ 49899, 0x876FF0 },    // PlayerCamera::CheckCameraCollision (call)
{ 49980, 0x87AE40 },    // ThirdPersonState::UpdateCameraCollision
{ 50680, 0x8A6F50 },    // GiftMenu::OpenMenu_Impl
{ 51080, 0x8C45E0 },    // LockpickingMenu::OpenMenu (call)
{ 51223, 0x8CE4E0 },    // MagicItemList::Update_Impl (position)
{ 51359, 0x8D4000 },    // MenuControls::UnregisterHandler (call)
{ 51360, 0x8D4140 },    // MenuControls::GetKeyRepeatRates
{ 51361, 0x8D4160 },    // MenuControls::SetKeyRepeatRates
{ 51421, 0x8D82D0 },    // MessageBoxMenu::Create
{ 51426, 0x8D8B20 },    // MessageBoxMenu::RemoveMessageFromQueue
{ 51839, 0x8FE180 },    // TweenMenu::CloseTweenMenu
{ 53204, 0x965C90 },    // SkyrimVM::Freeze (call)
{ 60173, 0xAAA610 },    // hkpAabbPhantom::castRay (position)
{ 60174, 0xAAA800 },    // hkpAabbPhantom::castRay (position)
{ 60175, 0xAAAA20 },    // hkpAabbPhantom::linearCast
{ 60181, 0xAAB050 },    // hkpAabbPhantom::setAabb
{ 60493, 0xAB0E50 },    // hkpWorld::RemoveEntity
{ 60554, 0xAB5EC0 },    // hkpWorld::LinearCast
{ 60790, 0xAC2240 },    // hkpShapePhantom::SetTransform
{ 61388, 0xAE3140 },    // hkpResponseModifier::SetInvMassScalingForContact
{ 61559, 0xAF5B20 },    // hkpCharacterRigidBody::SetLinearVelocity
{ 62431, 0xB1D980 },    // BSAnimationGraphManager::QueryAnimations
{ 62432, 0xB1DA80 },    // BSAnimationGraphManager::QueryAnimations
{ 62708, 0xB31F70 },    // BShkbAnimationGraph::SetGraphVariableInt
{ 62709, 0xB32030 },    // BShkbAnimationGraph::SetGraphVariableFloat
{ 62710, 0xB320F0 },    // BShkbAnimationGraph::SetGraphVariableBool
{ 66472, 0xC2ED60 },    // BSAudioManager::ReleaseAllSounds
{ 67237, 0xC4D920 },    // ControlMap::SetGamePadType (call)
{ 67245, 0xC4E600 },    // ControlMap::ToggleControls (call)
{ 67246, 0xC4E690 },    // ControlMap::StoreControls (call)
{ 67247, 0xC4E6B0 },    // ControlMap::LoadStoredControls (call)
{ 67252, 0xC4E8D0 },    // ControlMap::AllowTextInput (call)
{ 67316, 0xC51AC0 },    // BSInputDeviceManager::GetButtonNameFromID
{ 68203, 0xC7EA00 },    // BSWin32TaskletManager::GetSingleton (call)
{ 68207, 0xC7EB70 },    // BSTaskletManager::CreateTaskGroup
{ 70361, 0xCD8370 },    // NiPick::ctor
{ 70362, 0xCD8430 },    // NiPick::dtor
{ 70363, 0xCD8480 },    // NiPick::PickObjects
{ 74857, 0xD9C3D0 },    // BSParticleSystemManager::IsValidMasterParticleSystem
{ 74860, 0xD9C600 },    // BSParticleSystemManager::GetMasterParticleSystemAt (call)
{ 75462, 0xDBBE60 },    // Renderer::ApplyState
{ 75647, 0xDC7B50 },    // RenderTargetManager::SetCurrentDepthStencilTarget
{ 75648, 0xDC7BA0 },    // RenderTargetManager::SetCurrentCubeMapRenderTarget
{ 75654, 0xDC7D10 },    // Renderer::SetRenderTarget (call)
{ 75694, 0xDCF4F0 },    // State::SetCameraData (call)
{ 76421, 0xE136F0 },    // bhkCharacterController::TryMoveTo
{ 76426, 0xE13F10 },    // bhkCharRigidBodyController::GetSupportMass
{ 76683, 0xE2BCE0 },    // bhkCollisionFilter::SetLayerPairCollisionEnabled
{ 76684, 0xE2BD60 },    // bhkCollisionFilter::SetLayerBitfield
{ 87965, 0x1102370 },   // BSPathingLocation::ctor
{ 87978, 0x1102A80 },   // BSPathingLocation::GetNavMeshAndTriangle (position)
{ 87985, 0x11030F0 },   // BSPathingLocation::ResolveToClosestNavmeshAndTriangle
{ 88004, 0x1104A40 },   // FindTriangleForLocationFilterCheckDeltaZ::IsValidTri
{ 88498, 0x1120930 },   // IMovementState::CanStrafe
{ 88674, 0x112C080 },   // BSNavmesh::GetNormal
{ 97538, 0x1270B80 },   // ObjectTypeInfo::ReleaseData (call)
{ 99691, 0x12F6CF0 },   // ShadowSceneNode::AddLight
{ 99704, 0x12F8220 },   // ShadowSceneNode::RemoveAllLights (call)
{ 99741, 0x12FB9E0 },   // ShadowSceneNode::SetPortalGraph (call)
{ 99789, 0x12FF010 },   // Renderer::SubmitAccumulator
{ 99790, 0x12FF050 },   // Renderer::StartAccumulating
{ 99791, 0x12FF0E0 },   // Renderer::FinishAccumulatingPostResolveDepth
{ 99952, 0x130B2F0 },   // NiBackToFrontAccumulator::ClearItemsList
{ 99964, 0x130BBB0 },   // BSShaderAccumulator::RenderFirstPersonView_End (call)
{ 100496, 0x132BD50 },  // BSImagespaceShader::DispatchCopySubRegion
{ 100843, 0x1347FE0 },  // BSBatchRenderer::ClearAllRenderPasses
{ 101632, 0x1371E60 },  // BSLightingShader::GetVertexTechnique
{ 508302, 0x1EA9C10 },  // BGSTerrainManager::Enabled (data)
{ 514289, 0x1F85118 },  // BGSAutoWater::GetSingleton (data)
{ 514475, 0x1F8964C },  // BSPointerHandleManager::GetFreeListHead (data)
{ 514476, 0x1F89650 },  // BSPointerHandleManager::GetFreeListTail (data)
{ 514477, 0x1F89658 },  // BSPointerHandleManager::GetHandleManagerLock (data)
{ 514893, 0x2FC4658 },  // Pathing::GetSingleton (data)
{ 515518, 0x2FC62EC },  // Sky::GetSunsetBegin (data)
{ 515519, 0x2FC62F0 },  // Sky::GetSunsetEnd (data)
{ 516086, 0x2FDA660 },  // BGSDistantTreeBlock::GetAtlasTexture (data)
{ 516087, 0x2FDA668 },  // BGSDistantTreeBlock::GetSharedAlpha (data)
{ 516088, 0x2FDA670 },  // BGSDistantTreeBlock::GetTreeTypes (data)
{ 516108, 0x2FE8BA0 },  // BGSTerrainManager::LoadScreenUp (data)
{ 516109, 0x2FE8BA1 },  // BGSTerrainManager::CameraAboveMaxHeight (data)
{ 516111, 0x2FE8BA8 },  // BGSTerrainManager::GetActiveManager (data)
{ 516170, 0x2FE8D80 },  // BGSTerrainManager::GetTreeNode (data)
{ 516172, 0x2FE8D90 },  // BGSTerrainManager::GetLODRoot (data)
{ 516173, 0x2FE8D98 },  // BGSTerrainManager::GetLODLandRoot (data)
{ 516174, 0x2FE8DA0 },  // BGSTerrainManager::GetLODObjectRoot (data)
{ 516179, 0x2FE8DC8 },  // BGSTerrainManager::GetCameraTerrainLock (data)
{ 518923, 0x3010758 },  // CombatBlackboardFlag::GetHiding (data)
{ 519134, 0x3010DD8 },  // CombatBlackboardFlag::GetUsingCover (data)
{ 519544, 0x3011C18 },  // GiftMenu::GetFilterList (data)
{ 519545, 0x3011C20 },  // GiftMenu::GetShowStolenItems (data)
{ 519571, 0x3011CEC },  // GiftMenu::GetReceiverRefHandle (data)
{ 519572, 0x3011CF0 },  // GiftMenu::GetCallbackFn (data)
{ 519819, 0x3013AC8 },  // MessageBoxMenu::GetQueue, MessageBoxMenu::GetQueueSize, MessageBoxMenu::GetCurrentMessageBoxData (data)
{ 519822, 0x3013AE0 },  // MessageBoxMenu::GetQueueLock (data)
{ 524542, 0x316DCF0 },  // IOManager::GetSingleton (data)
{ 529913, 0x7EC770 },   // CombatBehaviorAction::Validate (position)
{ 529915, 0x7F1D50 },   // CombatBehaviorThread::Ascend
{ 530050, 0x833E70 },   // CombatBehaviorContextMagic::GetCastingType
