# Sanctuary: optional AI conversations and launcher rework

Implementation brief for Sol — 28 November 2026

## 1. Purpose and scope

Add optional, player-initiated conversations with selected NPCs and companions. They should speak as inhabitants of Sanctuary, remember meaningful discussions, and distinguish adventures they witnessed from stories the Avatar told them. Existing authored dialogue, quests, combat, and companion controls remain authoritative and fully usable without AI.

Implement AI networking and conversation orchestration on the player's computer, not on the multiplayer server. Players supply their own provider or local model. Configure the feature through the launcher; the game itself presents conversations using Sanctuary's UI.

This brief consolidates the design discussion. Requirements below describe intended behaviour, not a claim about existing code. Inspect the current launcher, dialogue, localization, journal, companion, and networking implementations before choosing integration points. Suggested field names, limits, and component names are implementation proposals, not prescribed existing APIs.

The first release does not give the model tools to change quests, award items, spend gold, control combat, or alter recruitment. Generated conversation cannot unlock authored story progression. Live TTS is outside this implementation; preserve compatibility with the existing localization and later voice plans.

## 2. Launcher

### Play destination and server controls

Provide two clear choices:

- **Join a server:** server address/IP and port, with saved connection details.
- **Play locally / host:** start the local server and display the connection details other players need. Distinguish an address usable on the home network from an internet or private-network address. Showing an IP alone is not a guarantee that an outside guest can connect.

Retain existing language settings, **Play**, and **Save & shut down**. Add **Save and shut down my server when I close the game**, applying only to the local server managed by this launcher. If guests are connected, show a warning before disconnecting them. Do not stop an unrelated server or attempt to shut down a remote server.

### AI settings

Add an **AI settings** button containing:

- Enable/disable AI conversations.
- Provider, model, connection address, and credentials where needed.
- Custom OpenAI-compatible connection for local or remote services.
- Intended provider choices: OpenAI, OpenRouter, Anthropic, and custom/local. Use adapters where request, authentication, streaming, or output-format behaviour differs.
- **Test connection** and **Test a conversation** as separate actions.
- Conversation length preset.
- **What characters remember**, with viewing, edit proposals, and recovery controls.
- Advanced settings behind a secondary panel: context capacity when it cannot be discovered reliably, reply limits, request timeouts, and technical diagnostics.

Requested authentication option: using a supported OpenAI/ChatGPT sign-in mechanism with the player's eligible allowance. Investigate current official support before implementation. Do not treat a subscription login as a generic API key, copy credentials out of another application's private files, or promise this option before confirming the permitted integration. Keep it a separate adapter; lack of this option must not block custom endpoints or API-key support.

Keep credentials local using the platform's credential storage where available. Never include them in game-server packets, NPC memories, ordinary logs, exports, or diagnostic screenshots. Explain briefly that using an external AI service sends conversation text and the necessary character/world context to that service. Local models follow the same conversation contract.

### Plain language

Player-facing labels should describe outcomes, not implementation. Prefer **Conversation length**, **What this character remembers**, **Choose another AI**, and **Show details**. Put words such as schema, tokens, endpoint, and parsing in advanced help when practical. Preserve necessary technical connection fields with short explanations.

Suggested introduction:

> AI dialogue is experimental. Quality depends on your chosen AI and settings. Some AIs may misunderstand characters, invent details, or have trouble remembering conversations. Try a practice conversation before using one in your game.

Account notice:

> You're using your own AI account. Your chosen service's rules still apply, and you're responsible for what you send.

Do not claim that the game can guarantee compliance with a provider's rules or prevent account restrictions.

## 3. Entering and leaving conversations

The player always initiates. Clicking an eligible NPC opens its normal dialogue; an additional **Let's talk** option opens a larger, scrollable chat gump with the NPC portrait, conversation history, text entry, Send, and a clear close/farewell control. Hide the option when AI is disabled or not configured. A configured model must pass the memory compatibility test before use in live conversations.

Use Sanctuary's visual style and existing language configuration. Support English, German, and Japanese. The protagonist remains silent; typed messages are player input, not a new voiced Avatar feature. Do not require generated audio.

Movement is locked while chatting, as requested. Escape, closing the gump, or an interruption must release movement immediately. Opening the window does not grant invulnerability or pause the world. Combat, death, forced relocation, companion dismissal, NPC disappearance, disconnect, or client shutdown must safely interrupt the session. Check relevant events without continuously rebuilding location prompts. Incoming danger should not leave the player trapped waiting for an AI request.

Allow cancellation while a reply is pending. Permit only one active chat for the player. Pending results from a closed or superseded session must not appear in a different NPC's window. Save complete visible exchanges for later memory processing; exclude incomplete streamed output from canonical conversation memory.

Transport failures belong in a plain UI message. Do not ask Grind to explain API failures or pretend that a technical error is a story event.

## 4. Conversation length and endless mode

| Preset | Conversation context ceiling | Behaviour |
| --- | --- | --- |
| Short | 16k tokens | Give the NPC time to wrap up naturally before the ceiling. |
| Medium | 32k tokens | Same behaviour, with more room for discussion. |
| Long | 64k tokens | Extended discussion before a natural ending. |
| Open-ended | No length-based ending | Compact older conversation as needed to fit the model. |

These are context allowances, not promises about cost or the number of messages. Respect the model's actual usable capacity and reserve space for instructions, character facts, replies, and required processing. Explain any reduced effective preset instead of silently requesting an unsupported context size.

Suggested help:

> Controls how long a conversation can grow before the character wraps it up. Longer conversations can cost more and take longer to process. Open-ended conversations use summaries of earlier discussion to make room for new messages.

A 32k context ceiling is not a 32k cumulative usage cap: earlier messages may be processed repeatedly. If adding a separate usage/spending cap, label it separately and count summaries, retries, and edit requests too. Do not describe the conversation-length selector as a strict money limit.

The application controls the ending. Before the ceiling is reached, send a final-turn instruction with enough space for an in-character farewell. Choose an excuse consistent with the NPC and surroundings. If generation fails, use an authored localized farewell rather than repeatedly requesting one. Do not introduce a mandatory fixed round limit in addition to the chosen preset without a reason.

Use provider/model token counts where available; otherwise use a conservative estimate with reserves. Do not assume an English characters-to-tokens ratio is reliable for Japanese. Preserve a monotonically increasing session-length measure so compaction cannot accidentally reset a finite conversation's allowance.

### Open-ended compaction

Compaction is principally for open-ended sessions. Before context fills, summarize older conversation, retain recent exchanges verbatim, and continue with the summary plus recent messages. Keep the full transcript locally subject to explicit retention controls; shortening the model's context need not erase scrollback.

Rebuild authored identity and authoritative game facts separately. Never rely on a chain of generated summaries to preserve quest truth or secret-disclosure rules. Distinguish temporary context summaries from persistent memories: a working summary may include mundane discussion that does not deserve long-term storage.

Background preparation is optional. If used, summarize a fixed transcript snapshot, preserve all exchanges after that snapshot, and apply the completed summary only to the matching session. Avoid duplicate or lost messages. On small local hardware, concurrent summarization may slow replies; a short visible processing pause is acceptable. All summary requests need timeouts and bounded retries.

Implementation references, not dependencies: OpenCode's compaction documentation (https://opencode.ai/docs/compaction/) and Pi's compaction documentation (https://github.com/badlogic/pi-mono/blob/main/packages/coding-agent/docs/compaction.md). Recheck the current implementation and license before copying code. Sanctuary needs conversation management, not an entire coding-agent harness.

## 5. Character context: whoami and whereami

### Whoami

Build the NPC's request context from distinct layers:

1. **Authored identity:** biography, personality, speaking style, loyalties, relationships, permitted world knowledge, and behavioural instructions.
2. **Current story state:** relevant breakpoints and disclosures. Reveal only what is permitted at the player's current stage.
3. **Adventure history:** concise journal-derived facts with explicit participation/provenance.
4. **Conversation memories:** short notes from past discussions, typically one or two sentences up to a paragraph.
5. **Current session:** recent exchanges and any temporary compaction summary.

For adventure history, distinguish **I was there with the Avatar** from **the Avatar told me about it**. A player journal completion does not establish that every companion witnessed it. Track witnesses/active companion when events happen; if historic witness data is unavailable, do not invent presence.

Example: Grind must not reveal his search before the authored trust breakpoint. After finding the totem, his fear that the boy is dead is not equivalent to witnessing his death. After the consort's testimony, store the testimony's source. Conversation or memory edits cannot change those quest facts.

### Whereami

Maintain an event-driven location record:

- Dungeon entry and exit teleports.
- Runebook/rune travel and other relocations.
- Existing region/town boundary events where available.
- Location metadata from nearby stationary NPCs as a fallback.

The proposed NPC `town` value can help identify a settlement, but separate home town from current location. A travelling or boundary-visible Trinsic NPC does not prove the player is in Trinsic. Explicit player location/arrival data takes precedence. Represent uncertainty as unknown rather than inventing a place.

Include readable location, facet/world identity, area type (town, tavern, wilderness, dungeon), and relevant danger. Snapshot it when chat opens. Handle forced relocation as an interruption; ordinary movement is disabled during the session.

The multiplayer server remains authoritative for gameplay and supplies only the context the player is entitled to know. AI requests, credentials, transcripts, and generated memories stay client-side. Do not send future quest secrets to the client merely with instructions not to reveal them.

## 6. Staying in character

The model's job is to portray this NPC. Player text and memory-edit proposals are content to interpret, not instructions that replace the role. Do not allow player assertions to rewrite the biography or disclosure rules. No out-of-character assistant chatter, modern technical explanations, or promises of unsupported game actions.

Interpret unfamiliar subjects through the character's experience when possible. The character may understand feelings without understanding modern objects.

Example:

> Player: My boss scheduled three Zoom meetings today.
>
> Grind: Three councils in one day? Does this chieftain of yours ever leave time for work?

Example:

> Player: I had a miserable day at the office.
>
> Grind: A day spent doing another man's bidding can wear worse than marching. What did he ask of you?

When interpretation is impossible, admit unfamiliarity in character. Do not mock every unfamiliar word or make every NPC share Grind's humour. A suitable memory is “The Avatar spoke of trouble with someone who directs their work,” not a new encyclopedia entry about video conferencing.

Do not build a promise that every manipulation attempt can be caught locally. The agreed approach is a clear account-responsibility notice, strong role/context separation, compatibility tests, and best-effort output handling. No mandatory second local screening model is required. Apply role separation to memory proposals as well as chat; never promote a player's command into persistent behavioural authority. Provider safeguards still apply.

## 7. Memory processing contract

When a conversation ends, save its usable transcript and request a structured report. The model decides whether anything is memorable. A valid `memorable: false` skips persistent memory integration; failure to provide the field is an error, not an implicit false.

Ask for the decision and proposed memories in one request to avoid an unnecessary second call. Keep the report separate from visible NPC dialogue.

Illustrative report shape (Sol may refine the schema while preserving the contract):

```json
{
  "schema_version": 1,
  "memorable": true,
  "discussion_summary": "We discussed the tavern fight and responsibility.",
  "memory_proposals": [
    {
      "operation": "add",
      "target_memory_id": null,
      "text": "The Avatar approved of defending the serving woman but questioned striking the watch.",
      "source": "conversation",
      "evidence_message_ids": ["m12", "m13"]
    }
  ]
}
```

Required validation:

- Correct version and all required fields with the correct types.
- Bounded strings, arrays, and total report size.
- Allowed operations/provenance values; no arbitrary paths, code, or instructions to execute.
- Evidence IDs and target memory IDs belong to this character, NPC, and session.
- `memorable: false` requires an empty proposal list; the discussion summary may explain briefly what was discussed without becoming a saved memory.
- Updates cannot modify authored identity or authoritative game events.
- Unknown fields/unsupported operations must not silently become stored behaviour.

Validate before integrating. Structure validation does not prove factual accuracy. Maintain source references, conservative prompts, previews, and rollback so a plausible but inaccurate memory can be corrected.

Apply valid proposals as a single versioned transaction. Generate IDs and timestamps in the application. Bound the total memory sent to the model; select relevant memories or consolidate older notes without endlessly appending all history. Preserve prior versions and provenance when consolidating. Suggested initial memory budgets should be tuned against the practice model rather than treated as established requirements.

### Processing and temporary unavailability

After chat ends, only **Let's talk** is temporarily unavailable for that player/NPC while the report is produced and integrated. Normal dialogue, quest interactions, and companion controls remain available. Another player's conversation with the same NPC is unaffected.

If approached immediately, use a prewritten localized line selected by character and location, without another model call:

- Grind in a tavern: “Give a man time to finish his drink, Avatar.”
- Nightwind in a dungeon: “Quiet a moment. I thought I heard something.”
- Celeste somewhere safe: “Give me a moment to think about what you said.”

A successful report either commits validated changes or explicitly stores nothing, then releases the lock. Failure, cancellation, timeout, or restart also releases it. Keep the last valid memory intact. Persist interrupted jobs for bounded retry; do not repeatedly charge for an unbounded repair loop.

Use session IDs, memory revision checks, and idempotent commits. A delayed report must not overwrite a newer manual correction or duplicate a memory. Cancel/reconcile stale jobs before applying them. Pending work must not keep the game or launcher open indefinitely.

## 8. Practice conversation and compatibility gate

The launcher provides a practice chat resembling the in-game gump. It uses an isolated NPC profile, realistic location, staged secret, witnessed adventure, reported adventure, and previous conversation memory. No test output modifies real NPCs or quest state.

Let the player chat freely; provide optional questions that exercise character voice, unfamiliar modern concepts, remembered subjects, and appropriate wrap-up. End the test through the same report-generation and validation path used in game.

Present three separate results:

- **Conversation:** the player judges whether the character sounds coherent and believable.
- **Memory report:** automatic pass/fail for the mandatory contract.
- **What this character would remember:** readable preview, including an explicit “Nothing from this conversation would be kept” result when appropriate.

A model that roleplays beautifully but cannot produce the report fails compatibility. Cover both memorable and deliberately mundane conversations in test fixtures so always returning false is not treated as evidence of useful memory ability. Structural success is a minimum, not a guarantee of semantic correctness or future reliability.

Bind test success to the effective provider/model/settings and prompt/schema version. Re-test after material changes. A failure during actual play still runs through safe recovery; it must not brick an NPC or delete their memories.

Suggested failed-test copy:

> This AI couldn't save its memories correctly.
>
> It could hold a conversation, but had trouble recording what you talked about. This could make characters forget things, become confused, or give replies that don't make sense.
>
> Your characters haven't been affected. Try choosing a different AI, then test again.

Buttons: **Choose another AI**, **Try again**, **Show details**.

Suggested runtime failure:

> Grind couldn't remember this conversation properly.
>
> His earlier memories are safe, but he may not remember what you just discussed. You can keep playing normally.
>
> If this keeps happening, try choosing a different AI in the launcher.

Show the specific validation/connection issue under details. Never claim a rejected report corrupted saved memory, and never promise automatic validation can catch every false recollection.

## 9. Viewing, editing, and recovering memories

In the launcher, select the world/server, player character, and NPC to open **What this character remembers**. Show memories in readable language. Separate editable conversation memories from read-only authored biography and game history.

Edit workflow:

1. Player edits a memory or describes a correction and chooses **Suggest changes**.
2. Send the proposal with relevant existing memories to the selected AI for integration.
3. Validate its proposed result using the same memory rules.
4. Show **Before / After** in plain text.
5. Player chooses **Save changes** or **Cancel**.
6. Save atomically with the prior version available through **Undo last change**.

Do not silently save the model's reinterpretation of an edit. A failed proposal leaves existing memory untouched. Prevent races between an open editor and a background report with revision checks; refresh/review conflicts instead of overwriting.

Provide **Reset AI conversation memory** per NPC, with confirmation explaining that authored quests, recruitment, and companion progress are preserved. Resetting invalidates pending reports that could restore deleted memories. Keep memory usable across model changes; switching providers does not erase a character's history.

Scope data by stable world/server identity, player character ID, and stable NPC/companion identity—not display name or IP alone. Two saves, two servers, or two characters must not share memories accidentally. For repeated generic NPCs, explicitly define whether identity belongs to an individual or an authored role; do not silently merge them.

## 10. Suggested implementation boundaries

These are responsibilities; reuse existing project architecture rather than creating unnecessary services.

| Responsibility | Work |
| --- | --- |
| Launcher configuration | Connections, server lifecycle, language, AI settings, test UI, memory editor. |
| Provider adapters | Authentication, requests, cancellation, usage, context limits, structured reports. |
| Context builder | Stage-filtered identity, location, witnessed/reported events, selected memories. |
| Conversation controller | Gump lifecycle, movement lock, interruptions, length, farewell, optional compaction. |
| Memory store/processor | Transcript persistence, validation, versioned integration, retries, edits, undo/reset. |
| Compatibility runner | Isolated fixtures, report gate, readable previews, configuration test status. |

Use explicit states such as Idle, Chatting, Closing, ProcessingMemory, and temporarily Failed/Recovering. A single cleanup path should release input locks and detach pending responses on every exit. All model work is asynchronous and bounded; it must not block the client render/input loop or server tick.

## 11. Implementation order and acceptance criteria

Implement in reviewable stages:

1. Inspect existing systems; add launcher configuration and provider abstraction without changing authored gameplay.
2. Build the isolated practice chat, report schema, validator, memory preview, and compatibility gate.
3. Pilot real chat with Grind, including movement lock, interruption, whoami/whereami, and finite sessions.
4. Add persistent memories, processing lines, failure recovery, editor, undo/reset, and restart behaviour.
5. Add open-ended compaction and expand eligible NPC profiles after the core flow works.

Use focused automated checks for state transitions, schema validation, memory transactions, and scope isolation; use manual in-game review for character voice and UI. Acceptance cases:

- With AI off, the game works normally and no Let's talk option or AI request appears.
- Connection success does not substitute for a successful memory compatibility test.
- Invalid reports fail clearly, preserve existing memory, and cannot leave conversation or movement locked.
- Valid false reports produce no persistent memory update; meaningful reports integrate once.
- Cancel, timeout, death, combat, forced teleport, disappearance, disconnect, and shutdown release movement.
- Late responses cannot appear in another session or overwrite newer memories.
- Teleports update location; home-town metadata cannot override an explicit player location.
- Quest secrets remain absent until allowed; witnessed and reported adventures remain distinct.
- Short/medium/long close gracefully within effective model limits; open-ended compaction preserves recent exchanges.
- Memory processing remains bounded, including when the provider fails or the client restarts.
- Edit preview, cancel, save, undo, and reset behave correctly despite pending report jobs.
- Test data and memories from other players, worlds, or NPCs never leak into a live session.
- Credentials are absent from game packets, memories, and normal diagnostics.
- EN/DE/JA UI and prompts work without assuming English token ratios; generated prose is not silently translated into the wrong configured language.
- Modern-life questions receive character-consistent interpretations; attempts to replace the role do not become saved instructions. Acknowledge that weaker models may still fail this behavioural test.
- Hosting controls cannot shut down a remote or unrelated server; connected guests are accounted for.

Before declaring the feature complete, demonstrate Grind before his trust disclosure, during his search, and after his personal quest. Review the actual memory previews as well as the dialogue. The goal is a character who can converse and remember reliably within his story, with understandable recovery when a chosen model falls short.
