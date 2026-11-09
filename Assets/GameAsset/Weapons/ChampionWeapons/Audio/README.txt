Link 武器音效素材

{
  "requestedCandidates": 214,
  "resolved": 214,
  "newWavs": 183,
  "reusedClips": 31,
  "unresolvedDynamicCalls": 5
}

Only player weapon Actor SLink users and their explicitly selected player/common branches are included; no sage/NPC voice or NPC weapon bank is copied.
AttackSwing player subgraph includes original size/material/attack-type candidates; a decoded call graph does not establish the active runtime condition for each animation.
ReactionHit and ArrangeParamTable entries are shared contact/material candidates; the native arrange consumer and random/condition evaluation are not reimplemented or claimed verified.
Great Eagle Bow source can select Release1/2/3/5; all source-user candidates are retained without claiming that every candidate is used by this bow's default three-arrow shot.
Blank/hooked SLink leaves remain in AudioMapping.unresolvedDynamicCalls; no placeholder has been converted into a fabricated sound.
Only complete PCM16/DSP BWAV is decoded; BARS prefetch prefixes are rejected. Existing Unity audio is reused by source SHA256 or decoded PCM16 SHA256.
This extraction supplies AudioClips and source mappings; it does not bind sounds to the current gameplay, Animator or skill graph.
