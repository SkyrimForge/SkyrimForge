// Offsets in SkyrimVR.exe 1.4.15 of identifiers CommonLib resolves and version-1-4-15-0.csv of VR Address Library 0.304.0 lacks, sorted by identifier.
// Two functions are equal if their instructions are, apart from RIP-relative displacements and the targets of branches that leave the function.
// A function with no unwind entry is recognized by its start on a 16-byte boundary after int3 padding.
// A unique pair is two equal functions, one in each executable, whose instructions occur once in each.
// A matched pair is a unique pair or two equal functions the CSV or this file places.
// Anchors are unique pairs and the functions the CSV and this file place. The nearest anchors around a function in SkyrimSE.exe 1.5.97 bound its range in SkyrimVR.exe.
// A CSV offset at which a unique pair places a different function is no anchor, and an entry here may take it. No other entry's offset is one the CSV gives.
// An unmarked entry is the only function in range equal to the identifier's, whose instructions occur once in each executable.
// An entry marked (data) is the offset every matched pair addresses where its SkyrimSE.exe function addresses the identifier's data.
// Two or more pairs address it, or one does and the nearest data already placed within 0x100 bytes lies at the same distance from it in both executables.
// An aligned pair is two functions the CSV or this file places whose instructions have the same codes and memory bases in order, but are not equal,
// and at least one of whose RIP-relative targets the CSV or this file places, each at the VR target in the same position.
// An entry marked (aligned data) is data no matched pair addresses, and the offset every aligned pair addresses where its SkyrimSE.exe function addresses the data.
{ 101632, 0x1371E60 },  // BSLightingShader::GetVertexTechnique
{ 508302, 0x1EA9C10 },  // BGSTerrainManager::Enabled (data)
{ 516050, 0x2FD4300 },  // BGSDistantObjectBlock::GetSnowLODMaterial (aligned data)
{ 516051, 0x2FD4308 },  // BGSDistantObjectBlock::GetSnowLODMaterialHD (aligned data)
{ 516052, 0x2FD4310 },  // BGSDistantObjectBlock::GetAshLODMaterial (aligned data)
{ 516053, 0x2FD4318 },  // BGSDistantObjectBlock::GetAshLODMaterialHD (aligned data)
{ 516087, 0x2FDA668 },  // BGSDistantTreeBlock::GetSharedAlpha (data)
{ 516088, 0x2FDA670 },  // BGSDistantTreeBlock::GetTreeTypes (data)
{ 516109, 0x2FE8BA1 },  // BGSTerrainManager::CameraAboveMaxHeight (data)
{ 516172, 0x2FE8D90 },  // BGSTerrainManager::GetLODRoot (data)
{ 519336, 0x3011410 },  // Console::GetCommandScriptParentQuest (aligned data)
