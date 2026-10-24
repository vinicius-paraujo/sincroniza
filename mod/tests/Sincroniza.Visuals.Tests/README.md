# Visual continuity checks

Run `dotnet test tests/Sincroniza.Visuals.Tests` from `mod/`, with the local HKMP reference configured.

`BodyContinuityTests` links the production `VisualBody` source and replaces Unity with small deterministic doubles. It checks every material assignment, effect-block replacement, independent players sharing source assets, pooled-body reassignment, missing art, unsupported collections and cleanup. These are algorithm tests; they do not execute Unity or prove the quality of the artwork.

`VisualDeliveryTests` runs the production server service, packet factory and packets against the installed HKMP assembly. Interface proxies supply connections and route sends into HKMP's real pending-update buffer. Its timers are never started. The snapshot test combines multiple players and a live choice before one flush, so a single-data overwrite cannot pass. The byte round trip checks the actual collection encoding. This does not establish a network connection.

Finally, the development mod runs full animation sequences and two real clients. Those checks validate the engine and network integration after the cheaper tests pass. They record effective textures and screenshots separately: a correct texture can still contain unfinished frames.
