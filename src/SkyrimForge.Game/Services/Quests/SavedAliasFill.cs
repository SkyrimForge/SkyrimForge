namespace SkyrimForge.Game;

// A fill by unique actor has ActorBaseId, and a fill from a location by a location ref type has LocationId and LocationRefTypeId.
internal sealed record SavedAliasFill(FormId<ActorBase>? ActorBaseId, FormId<Location>? LocationId, FormId<LocationRefType>? LocationRefTypeId);
