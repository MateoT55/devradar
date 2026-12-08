# DevRadar: guía para trabajar en este repo

Portal personal de noticias de programación. Sitio estático (GitHub Pages) + pipeline en C# que corre en GitHub Actions y guarda JSON en `data/`.
La especificación completa está en `PROMPT-DevRadar.md`; el estado del trabajo, en `PROGRESS.md`; las decisiones tomadas, en `docs/DECISIONES.md`.

## Idioma

- Interfaz, contenidos, logs para el usuario y documentación: español rioplatense.
- Código (clases, métodos, variables) y comentarios de código: inglés.

## Estructura

- `src/DevRadar.Core`: modelos, reglas, puntuación, deduplicación, validaciones de IA. Sin red, disco ni Gemini.
- `src/DevRadar.Pipeline`: adaptadores de fuentes, cliente Gemini, almacenamiento, comandos CLI.
- `tests/DevRadar.Tests`: xUnit con fixtures (`Fixtures/`) y fakes (`Fakes.cs`). Nunca usan la red ni Gemini real.
- `tests/e2e`: Playwright sobre el sitio armado con `node tools/build-site.mjs`.
- `web/`: sitio estático sin framework ni build. Módulos ES.
- `config/`: `profile.json`, `sources.json`, `settings.json`. `prompts/`: prompts de Gemini. `schemas/`: esquemas de los JSON de `data/`.

## Comandos

```text
dotnet build -warnaserror
dotnet test
dotnet run --project src/DevRadar.Pipeline -- daily [--date AAAA-MM-DD] [--force] [--dry-run] [--no-ai]
dotnet run --project src/DevRadar.Pipeline -- weekly [--week AAAA-Www] [--force] [--dry-run] [--no-ai]
dotnet run --project src/DevRadar.Pipeline -- check-sources [--enabled] [--id ID]
dotnet run --project src/DevRadar.Pipeline -- validate
node tools/build-site.mjs _site       # arma el sitio con los datos
cd tests/e2e && npx playwright test   # tests del sitio
```

## Reglas que no se negocian

- Costo cero. Nada de Reddit, scraping de LinkedIn/X ni "Grounding with Google Search".
- `GEMINI_API_KEY` solo en GitHub Secrets o `dotnet user-secrets`. Nunca en código, logs, frontend ni URL.
- A Gemini solo va contenido público y el perfil genérico. Sin datos personales en el repo (es público).
- El puntaje lo calcula C#, nunca la IA. La IA no genera URL; todo lo que devuelve pasa por `AiOutputValidator`.
- Frontend: `textContent`, nunca `innerHTML`; solo enlaces http/https con `rel="noopener noreferrer"`; CSP sin scripts en línea.
- Sin MediatR, CQRS, Docker ni capas extra. Interfaces solo en `INewsSource`, `IAiClient`, `IEditionStore`. Reloj con `TimeProvider`.

## Al cerrar una fase

Correr tests, commit, y actualizar `PROGRESS.md` (hecho, pendiente, próximo paso).
