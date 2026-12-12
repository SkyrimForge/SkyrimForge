namespace SkyrimForge.Game;

// Fill is null if ReferenceId was set directly. Otherwise the game chose ReferenceId by Fill, and it fills the alias by Fill again after a load.
// FillQuestId is the ID of the quest that made the fill, which a save records as a promotion owner of the reference.
internal sealed record SavedAlias(FormId<ObjectReference> ReferenceId, bool HasCreatedMarker, SavedAliasFill? Fill, FormId<Quest>? FillQuestId);
