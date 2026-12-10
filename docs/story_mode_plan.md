# CORALINE: THE OTHER WORLD — STORY MODE EXPANSION PLAN
**Author:** Noor (`@nooroo760`)  
**Tech Stack:** C# .NET 8 / OpenTK 4 (OpenGL 4.5) / SharpGLTF (`.glb` 3D Models) / NAudio / StbImageSharp / xUnit  
**Design Principle:** Build directly on top of the existing Weeks 1–2 architecture (`Core/`, `GameLogic/`, `Audio/`, `Rendering3D/`, `Tests/`) — **zero rewrite** of existing stealth, collision, A\*, LOS, post-processing, or HUD systems.

---

## 1. Story Mode Overview (5 Acts — Film-Faithful Flow)

```text
[Act 1: Real World — Dull & Lonely]
  Gray/boring Pink Palace house + dead withered garden.
  Talk to Real Mom & Real Dad (distracted, barely answer).
  Discover the Small Door in the Drawing Room.
        │
        ▼  (Interact with Small Door -> Animated Glittery Tunnel — NO instant Tab teleport)
[Act 2: Cozy Other World — First Visit]
  Vibrant, colorful cozy home + blooming magical garden + glowing feast table.
  Meet warm, attentive Button-Eyed Other Mother & Other Father.
  Interact with Coraline's Bed -> Sleep transition -> Automatically wakes up back in Real World.
        │
        ▼  (Coraline misses the Other World and goes back through the glittery tunnel)
[Act 3: The Button Offer & The Trap]
  Button-Eyed Parents offer Coraline buttons for her eyes (Dialogue Choice).
  Coraline refuses -> Small Door SLAMS & LOCKS (no going back!).
  Cozy Other World fractures into Nightmare Other World; Parents transform into Monster Forms.
        │
        ▼
[Act 4: The Ghost Eyes Hunt — Existing Stealth Core]
  Reuses Guard FSM, LOS vision cones, A* chase, noise ripples, and distractions.
  Seeing Stone (`Tab`) now acts as an X-Ray lens to locate Ghost Eyes & monsters through walls
  (does NOT teleport between worlds in Story Mode).
  Collect all 3 Ghost Eyes across House + Garden -> Small Door unlocks.
        │
        ▼
[Act 5: Final Boss Level — Spider-Beldam Escape]
  Other Mother transforms into her Spider-Beldam creature form on a collapsing web-arena/corridor.
  Boss uses Stalk, WebShot (sticky slow zones), and telegraphed SpiderLunge attacks.
  Dodge webs, sprint to the Small Door, and hold `E` to slam it shut and escape!
```

---

## 2. 3D Model Asset Pipeline (`.glb` Standard)

* **Preferred Format:** **`.glb` (Binary glTF 2.0)** — single self-contained binary file with embedded geometry, normals, UVs, PBR/base-color materials, and textures (avoids broken `.mtl`/texture paths in `.obj` and unsupported `.usdz`).
* **Loader Library:** `SharpGLTF.Core` NuGet package (100% managed C# .NET 8 — works identically on Windows and GitHub Actions Linux CI with zero native C++ DLL issues).
* **Asset Directory Convention:**
  ```text
  Assets/Models/
  ├── coraline.glb
  ├── real_mom.glb
  ├── real_dad.glb
  ├── other_mom.glb
  ├── other_mom_monster.glb
  ├── other_dad.glb
  ├── other_dad_monster.glb
  ├── clothes_buttons_pack_-_4_detail_levels.glb
  ├── coraline_key_and_stuff.glb
  ├── coraline_cake.glb
  └── coraline_garden.glb
  ```
* **Headless Fallback Rule:** `GameLogic/` and `Tests/` never touch `.glb` files or OpenGL. If a `.glb` file is missing at runtime, `ModelLoader` cleanly falls back to existing primitives/billboards.

---

## 3. Shared Contract Extensions (`Core/`)

1. **`StoryPhase` Enum:**
   `RealWorldIntro`, `TunnelToOther`, `OtherWorldCozy`, `SleepToReal`, `RealWorldReturn`, `ButtonOffer`, `NightmareHunt`, `SpiderBossEscape`, `Victory`
2. **`WorldMood` Enum:**
   `RealBoring`, `OtherCozy`, `OtherNightmare`, `SpiderWebWorld`
3. **`DialogueSnapshot` Record:**
   `bool IsActive`, `string Speaker`, `string Line`, `IReadOnlyList<string> Choices`
4. **`RenderSnapshot` Additions (Strictly Read-Only):**
   * `StoryPhase CurrentPhase`
   * `WorldMood ActiveMood`
   * `float TunnelTransitionProgress` (`0.0f` → `1.0f`)
   * `float SleepFadeProgress` (`0.0f` → `1.0f`)
   * `bool IsSmallDoorLocked`
   * `DialogueSnapshot? ActiveDialogue`
   * `string ObjectiveHint`
5. **New `EntityType` Values:**
   `RealMom`, `RealDad`, `OtherMom`, `OtherDad`, `SpiderBeldam`, `Bed`, `FeastTable`, `WebProjectile`, `WebZone`

---

## 4. Implementation Breakdown (Tickets #21 – #36)

* **Noor (`Core/`, `GameLogic/`, `Audio/`, `Assets/`, `Rendering3D/`, `Tests/`):** All 16 Tickets (`#21` – `#36`)

### Phase 1 — Foundations: 3D Models, Story Contracts & Garden Map

* **#21 (Noor)** — `feat/noor-story-contracts`  
  Extend `RenderSnapshot`, `EntityType`, and `GameEventBus` with `StoryPhase`, `WorldMood`, `DialogueSnapshot`, `TunnelTransitionProgress`, `SleepFadeProgress`, `IsSmallDoorLocked`, and story events (`StoryPhaseChangedEvent`, `DialogueAdvancedEvent`, `ButtonOfferRefusedEvent`, `BossAttackEvent`).
* **#22 (Noor)** — `feat/noor-model-loader`  
  Add `SharpGLTF.Core` to `CoralineGame.csproj`, build `ModelLoader` + `ModelMesh` (`IDisposable` VAO/VBO/EBO/Texture cleanup), and replace character/prop placeholders with `.glb` models from `Assets/Models/` with graceful fallback.
* **#23 (Noor)** — `feat/noor-garden-and-story-map`  
  Add outdoor **Garden** zone, **Bed**, **Feast Table**, and NPC spawn coordinates to the house map (`Assets/Maps/story_house_garden.json`), updating `MapLoader` and `CollisionResolver` while keeping existing Level 1 tests green.
* **#24 (Noor)** — `feat/noor-mood-and-garden-visuals`  
  Drive lighting, floor/wall palettes, and garden props from `WorldMood`: dull gray house + dead garden (`RealBoring`), warm colorful house + blooming glowing garden + glowing feast (`OtherCozy`), and twisted dark house + thorny briars (`OtherNightmare`).

### Phase 2 — Acts 1–2: Real World, Dialogue, Glittery Tunnel & Cozy Other World

* **#25 (Noor)** — `feat/noor-dialogue-and-act1-act2`  
  Implement `StoryDirector` & `DialogueSystem`: distracted Real Mom/Dad replies; Small Door discovery triggers `TunnelToOther` (disabling `Tab` world teleport in Story Mode); warm Button-Eyed Parents dialogue in Cozy Other World; interacting with **Bed** triggers `SleepToReal` auto-return.
* **#26 (Noor)** — `feat/noor-glittery-tunnel`  
  Build `TunnelTransitionRenderer` + GLSL shaders (`tunnel_vertex.glsl`, `tunnel_fragment.glsl`): animated swirling indigo/violet/gold **glittery sparkle tunnel** with Coraline moving through when `TunnelTransitionProgress` is active, plus smooth fade-to-sleep overlay for `SleepFadeProgress`.
* **#27 (Noor)** — `feat/noor-dialogue-ui`  
  Build `DialogueOverlayRenderer` (speaker portrait, dialogue box, `[E]` prompt, and `[1]/[2]` choice buttons for the Button Offer) strictly reading `RenderSnapshot.ActiveDialogue`.
* **#28 (Noor)** — `feat/noor-story-audio`  
  Extend `AudioTriggerSystem` with Story Mode audio cues: magical glittery tunnel chime, cozy chime/lullaby, Small Door slam/lock sound, monster transformation sting, and Spider-Beldam hiss/lunge SFX.

### Phase 3 — Acts 3–4: The Button Offer, Monster Transformation & Ghost Eyes Hunt

* **#29 (Noor)** — `feat/noor-button-offer-and-trap`  
  Second visit flow: returning through the tunnel triggers **The Button Offer**; refusing sets `IsSmallDoorLocked = true`, shifts `WorldMood` to `OtherNightmare`, converts Other Parents into hostile `GuardAgent` monster forms, and launches the **3 Ghost Eyes Hunt** (with `Tab` functioning purely as the Seeing Stone X-Ray lens).
* **#30 (Noor)** — `feat/noor-monster-swap-vfx`  
  Swap `.glb` character models dynamically by `StateTag`/`WorldMood` (Cozy Button-Eyed Parents → Monster Parents), add transformation screen-shake/color-fracture flash, and render locked chains/bars on the Small Door while `IsSmallDoorLocked` is true.

### Phase 4 — Act 5: Final Boss Level (Spider-Beldam) & Verification

* **#31 (Noor)** — `feat/noor-spider-boss-level`  
  Create `Assets/Maps/level2_spider_lair.json` (web arena & crumbling escape corridor to the Small Door) and `SpiderBeldamBoss.cs` FSM: `Stalk`, `WebShot` (spawns sticky slow zones), `SpiderLunge` (telegraphed charge), and final corridor chase pressure.
* **#32 (Noor)** — `feat/noor-spider-boss-visuals`  
  Render `spider_beldam.glb` with skittering/lunge motion, glowing telegraph danger lines before lunges, 3D cobweb arena strands, web projectile/trap visuals, and Victory escape visuals.
* **#33 (Noor)** — `feat/noor-web-hazards-and-escape`  
  Implement sticky web slow-down debuff (`MoveSpeed` multiplier), Spider-Beldam contact catch vs. dodge, and final Small Door hold-to-slam transition to `StoryPhase.Victory`.
* **#34 (Noor)** — `feat/noor-title-and-story-hud`  
  Add Start Screen (`Story Mode` / `Classic Stealth Mode`), chapter indicator, objective icon/bar, and quick `R` retry-act flow on Button-Eyes Game Over.
* **#35 (Noor)** — `test/noor-story-and-boss-xunit`  
  Headless xUnit integration suite testing the complete 5-Act story loop: Real Parents dialogue → Glittery Tunnel → Cozy Other World → Bed Sleep return → Button Refusal + Door Lock → 3 Ghost Eyes Hunt → Spider-Beldam Boss phases & sticky webs → Victory.
* **#36 (Noor — Final Polish)** — `fix/noor-story-mode-playtest`  
  Full end-to-end playtest of Acts 1–5 with all `.glb` models, GPU `IDisposable` leak audit on `ModelMesh`/shaders, balancing, and final PR merges.

---

## 5. Quality Guardrails (Unchanged from Weeks 1–2)

* **File Discipline:** Every `.cs` file stays strictly **< 200 lines**.
* **Branch Naming:** `<type>/noor-<feature>` — no direct pushes to `main`.
* **Pre-Merge Gate:** `dotnet build Coraline.sln` (0 warnings, 0 errors) + `dotnet test Coraline.sln` (100% passing headless xUnit tests).
* **Architecture & Rendering Quality Checklist:**
  * **Core & GameLogic:** `RenderSnapshot` immutability, story FSM/boss AI edge cases, `< 200`-line discipline.
  * **Rendering & GPU:** `IDisposable` GPU buffer/model/texture/shader cleanup, zero gameplay logic leakage into `Rendering3D/`, clean `GL.DebugMessageCallback`.
