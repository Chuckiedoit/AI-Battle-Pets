# Provider adapters and plugins

Each pet selects a provider ID, model ID, base URL and system instruction. A service profile supplies defaults. The active pet's saved URL determines the actual destination. Supply the **base URL**, including its version prefix if applicable. The adapter appends the route shown below. Model examples can change or require separate access. Check availability and billing in the provider's console.

## Built-in profiles

| ID | Default base URL | Route and protocol reference | Default model |
| --- | --- | --- | --- |
| `openai` | `https://api.openai.com/v1` | [POST /responses](https://developers.openai.com/api/reference/resources/responses/methods/create) | [gpt-5.4-mini](https://developers.openai.com/api/docs/models/gpt-5.4-mini) |
| `anthropic` | `https://api.anthropic.com/v1` | [POST /messages](https://platform.claude.com/docs/en/api/messages/create) | `claude-haiku-4-5` |
| `gemini` | `https://generativelanguage.googleapis.com/v1beta` | [POST /models/{model}:generateContent](https://ai.google.dev/api/generate-content) | [gemini-3.8-flash](https://ai.google.dev/gemini-api/docs/models) |
| `deepseek` | `https://api.deepseek.com` | [POST /chat/completions](https://api-docs.deepseek.com/) | `deepseek-flash` |
| `xai` | `https://api.x.ai/v1` | [POST /responses](https://docs.grok.com/developers/model-capabilities/text/generate-text) | `grok-4.7` |
| `openrouter` | `https://openrouter.ai/api/v1` | [POST /chat/completions](https://openrouter.ai/docs/api/api-reference/chat/create-a-chat-completion) | [openai/gpt-5.4-mini](https://openrouter.ai/openai/gpt-5.4-mini) |
| `ollama` | `http://127.0.0.1:11434` | [POST /api/chat](https://docs.ollama.com/api/chat) | `gemma4`, installed separately |
| `compatible` | `http://127.0.0.1:8080/v1` | [POST /chat/completions](https://developers.openai.com/api/reference/resources/chat/subresources/completions/methods/create) | Replace `local-model` with the server's model ID |

Cloud services generally require a separate API account. A chat subscription, browser session or cookie cannot authenticate these adapters. OpenRouter can forward requests to downstream providers. Check their data practices before sending sensitive material. For strict offline use, select an installed local model and [disable Ollama cloud features](https://docs.ollama.com/faq#how-do-i-disable-ollamas-cloud-features). The app restricts the Ollama endpoint to loopback and rejects common cloud tags. It cannot verify what a local service does with a request.

## What is sent

The app sends a single question, optional system instruction and model selection, with protocol-specific generation parameters. The generation limit is 2,048 output tokens. Usage counts may include reasoning tokens. Requests do not include earlier conversation turns, pet artwork, account balances or local usage records. Responses adapters request `store: false`. Provider retention and safety policies still apply. Testing a model calls its generation endpoint and may incur charges.

The registry authenticates through a bearer header, Anthropic's `x-api-key` and version header, or Gemini's [`x-goog-api-key` header](https://ai.google.dev/gemini-api/docs/quickstart). Use a [workspace-scoped Anthropic developer key](https://platform.claude.com/docs/en/api/overview#authentication). The adapter omits the additional workspace header needed for organization-scoped keys. Ollama receives no key. Loopback `compatible` services may omit the key.

TLS certificate checks use the system defaults. Only direct connections are attempted, without redirects, proxy authentication or cookies. HTTPS is required except for `ollama` and `compatible` at `127.0.0.1`, `localhost` or `[::1]`. A custom endpoint is a separate trust decision even under a built-in provider ID. Never put credentials in an endpoint, model name, system instruction or plugin.

### Balance capability

Balance lookups send only a GET request with authentication and cache-control headers to the exact default service base, allowing a trailing slash. No plugin may register a balance endpoint.

* [DeepSeek GET /user/balance](https://api-docs.deepseek.com/api/get-user-balance/) returns the account's `total_balance` including grants. One unambiguous CNY or USD balance is required. Multiple currencies cannot be summed without an exchange rate.
* [OpenRouter GET /key](https://openrouter.ai/docs/api_reference/limits) exposes the current key's remaining spend cap in USD through `data.limit_remaining`. This value covers the key's own cap only. Account-wide credits, organization spending restrictions and subscription allowances are separate. Both `limit` and `limit_remaining` must be numeric, nonnegative and consistent. A key with no configured cap produces an unavailable result. Do not supply a management key.

The registry rejects missing, malformed and unsupported balances. A verified zero is valid. Token accounting also leaves unknown values unset. Anthropic counts include cache creation and reads when present. Gemini output includes reported thought tokens. Charge estimates using local rates cannot reflect every provider-specific billing rule.

## Add a declarative provider

Use [plugin-example.json](../examples/plugin-example.json) as a starting point. Replace the reserved `.invalid` destination and model with values from the intended provider. Import the file through Settings, select the new ID for either pet, verify the destination and enter a credential scoped to that service. Importing or loading a profile makes no request.

| Field | Accepted values |
| --- | --- |
| `id` | `plugin-` followed by 1–32 lowercase ASCII letters, digits or hyphens. The first character after the prefix must be alphanumeric. |
| `protocol` | `chat` uses Chat Completions with `max_tokens`. `responses` uses Responses. `anthropic` uses Messages. `gemini` uses generateContent. |
| `endpoint` | HTTPS base URL up to 512 characters, optional port and simple path. No user info, queries, fragment, percent escapes or traversal. |
| `model` | A model ID up to 160 characters. Use a bare Gemini model ID without `models/`. |

The plugin format is a flat UTF-8 JSON object up to 4 KiB with exactly those four string fields. Its restricted syntax rejects escaped values, duplicate fields, nested objects, scripts, arbitrary headers and additional keys. Use a regular file on local storage. Each installation accepts up to 32 profiles and rejects duplicate IDs. The loader rechecks each file on startup and skips invalid entries. The importer only writes validated fields to the per-user plugins directory. Imported plugins do not execute native code. Check the endpoint yourself before supplying an API key. A valid file does not establish the provider's trustworthiness.

## Implement a new wire protocol

1. Add a sealed `ProviderAdapter` in [Adapters.cs](../src/Providers/Adapters.cs). Implement a fixed relative route, request object and reply parser. Only override `Authenticate` if the service requires a different header. Keep operational credentials out of URLs, bodies, diagnostics and source.
2. Register the profile and official base in [ProviderRegistry.cs](../src/Providers/ProviderRegistry.cs). Keep model choices out of rendering and combat. Reuse the shared transport, its 90-second deadline, 1 MiB response limit and sanitized exceptions.
3. Return visible answer text and nullable input/output counts. Discard tool calls, hidden reasoning and display directives. Add a quota implementation only after verifying a documented provider endpoint, authentication scope, unit and failure semantics.
4. For declarative reuse, add a reviewed protocol name to [Plugins.cs](../src/Providers/Plugins.cs). Never load assemblies or run commands from a plugin directory.
5. Add deterministic fixtures to [ProviderTests.cs](../tests/ProviderTests.cs). Assert the route, headers, payload, response parsing, missing usage, invalid input, cancellation and secret handling. The test handler is in memory and needs no provider credentials.
