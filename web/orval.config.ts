import { defineConfig } from 'orval'

/**
 * The API client is generated from the API's OpenAPI document (Development only): `yarn api:gen` with the API
 * running (`dotnet run --project src/Punchcard.Api`, profile http on :5176; API_URL changes it).
 * src/api/endpoints and src/api/models are generated - never edit them by hand; they are rewritten every time.
 */
const api = process.env.API_URL ?? 'http://localhost:5176'

export default defineConfig({
  punchcard: {
    input: { target: `${api}/openapi/v1.json` },
    output: {
      mode: 'tags-split',
      target: 'src/api/endpoints',
      schemas: 'src/api/models',
      // TanStack Query hooks (useMe, useSignIn...) over our fetch mutator, no axios
      client: 'react-query',
      httpClient: 'fetch',
      clean: true,
      prettier: false,
      override: {
        // the session cookie, problem+json refusals as ApiError, and the plain body as the result
        mutator: { path: 'src/api/mutator.ts', name: 'apiFetch' },
        fetch: { includeHttpResponseReturnType: false },
        query: { signal: true },
      },
    },
  },
})
