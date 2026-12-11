# Decisiones

Registro de lo que el documento de especificación no definía y cómo se resolvió. Lo más simple que cumple los requisitos.

## Entorno y estructura

- **.NET 10 (SDK 10.0.401)**, solución `DevRadar.slnx`. `global.json` fija 10.0.100 con `rollForward: latestFeature`.
- **Paquetes**: AngleSharp, System.ServiceModel.Syndication, Microsoft.Extensions.Http.Resilience, Microsoft.Extensions.Hosting (DI, configuración y user-secrets) y JsonSchema.Net (para validar `data/` contra `schemas/` en CI).
- **`data/jobs/AAAA-MM-DD.json`**: carpeta extra, no prevista en la estructura, para los avisos laborales que alimentan las métricas semanales. Solo guarda un texto corto por aviso. No se publica en el sitio.
- **`schemas/`**: carpeta extra con los esquemas JSON versionados de las ediciones e índices.
- **`tools/build-site.mjs`**: arma `_site/` con `web/` + los datos públicos (`index`, `search-index`, `daily`, `weekly`, `state/source-health`, `state/ai-usage`) + `profile.json` y `sources.json`. `seen.json` y los avisos quedan fuera del sitio.

## Recolección

- **Ítems sin fecha se descartan**: sin fecha no se puede verificar que sean recientes.
- **RSS**: se intenta primero con `SyndicationFeed`; si el feed rompe su parser estricto (fechas con zonas como `EST`, versiones raras), se usa un lector tolerante con `XDocument`.
- **ETag / Last-Modified**: se guardan en `source-health.json` junto con la fecha de edición en que se obtuvieron, y solo se reutilizan en fechas posteriores. Así, regenerar la edición del mismo día (reemplazar la básica o `--force`) nunca recibe un 304 que deje la edición vacía.
- **Timeouts**: 20 s por intento (Polly), 2 reintentos exponenciales con `Retry-After`, el cuerpo se lee dentro del timeout, y un techo duro por fuente para que un sitio lento no frene la ejecución.
- **1 pedido simultáneo por dominio**: `HostLimiterHandler` con un semáforo por host.
- **User-Agent**: `DevRadar/1.0 (+URL del repo; personal news digest; respects robots.txt)`. En Actions la URL sale de `GITHUB_REPOSITORY`; en local, de `settings.json`.
- **robots.txt**: lector propio mínimo (grupos por user-agent, Allow/Disallow, comodines, gana la regla más larga). Si `robots.txt` da 401/403/5xx o falla la red, no se baja la página.
- **Avisos laborales**: no se publican uno por uno. Solo se usan para métricas agregadas. Remotive pide mencionarlo como fuente: el informe semanal lista las fuentes de la muestra.
- **Comentarios de HN**: se leen hasta 10 de primer nivel solo para las finalistas que vienen de HN o tienen una discusión de HN relacionada.

## Deduplicación

- **Similitud de títulos**: Jaccard sobre palabras significativas (sin acentos ni palabras vacías), umbral 0,6, y al menos 3 palabras en común (o títulos idénticos) para evitar coincidencias casuales.
- **Fuente principal**: gana la que no es agregador (HN es agregador), después la de mayor confiabilidad y después la más antigua. Las demás quedan como relacionadas y aportan puntos y comentarios.
- **Actualización de un tema**: un artículo parecido a uno ya publicado entra como `isUpdate: true` solo si es al menos 24 h más nuevo y su título trae un número/versión nuevos o una palabra de actualización ("patched", "disponible", "GA", etc.). Si no, es un duplicado.

## Prefiltro y puntaje

- **Cupo por sección**: 120 / 8 = 15 candidatas por sección en una primera pasada; lo que sobra se completa por puntaje.
- **Orden previo sin IA (`RuleRater`)**: relevancia 2 de base, +1 si la sección es prioritaria, +1 si menciona algo de `boost`, +1 si menciona algo de `knows` o `learning`; 0 si toca un tema de `ignore`. Impacto y utilidad quedan ausentes y se excluyen del puntaje. Se usa para ordenar candidatas y en la edición básica.
- **Temas ignorados**: se filtran con las frases de `profile.ignore` y con `settings.prefilter.ignoreKeywords` (equivalentes en inglés, porque la mayoría de las fuentes están en inglés). Además, la IA recibe el perfil y pone relevancia 0, que descarta la noticia.
- **Repercusión**: `min(1, log(1 + puntos + comentarios) / log(1 + referencia))`, con la referencia configurada por fuente (`params.communityReference`), así 300 puntos en HN no pesan igual que 300 reacciones en DEV.
- **Relevancia 0 ⇒ puntaje 0**, sin importar el resto.

## IA

- **Modelos (consultado el 2026-12-08 en la documentación oficial)**: principal `gemini-3.8-flash` (estable, nivel gratuito, thinking mínimo permitido `low`), respaldo `gemini-3.5-flash-lite` (estable, nivel gratuito, thinking `minimal`). `gemini-2.5-flash` figura como deprecado. Se configuran en `settings.json` con su `thinkingLevel`.
- **Salida estructurada**: `generateContent` con `responseMimeType: application/json` y `responseJsonSchema`. Las longitudes se vuelven a controlar en código porque la API ignora `maxLength`.
- **Reserva de llamadas**: la clasificación deja guardadas las llamadas de los resúmenes (+1 reintento) y la conclusión; si la cuota no alcanza, se clasifican solo las mejores candidatas según el orden previo.
- **429**: se cuenta la llamada, se respeta la espera (`Retry-After` o `retryDelay`, hasta 60 s), y se pasa al modelo de respaldo. El modelo que dio 429 no se vuelve a usar en esa ejecución.
- **Números**: cada número o versión del resumen tiene que aparecer en el texto de origen (título, contenido y comentarios). Se normalizan separadores de miles y "10" equivale a "10.0".
- **Enlaces**: cualquier texto con algo parecido a una URL o dominio se rechaza.
- **Si la conclusión falla**, la edición sale igual en modo `ai`, sin conclusión.
- **`--force` con la IA caída** nunca reemplaza una edición completa por una básica.
- **Recorte por palabras**: si la edición pasa de 1.000 palabras, se sacan primero las opcionales de menor puntaje.

## Fuentes: verificación del 2026-12-08

Probadas con `check-sources` (respuesta, parseo y contenido reciente en 30 días).

| Fuente | Resultado |
|---|---|
| .NET Blog, JetBrains .NET, Milan Jovanović, Andrew Lock | OK (Andrew Lock publica cada 2 semanas) |
| Releases de dotnet/runtime, aspnetcore, efcore | OK por la API de GitHub |
| GitHub Advisories NuGet (high/critical) | OK |
| DEV `csharp`/`dotnet`/`aspnetcore` | Con `minPoints` 5 quedaba vacía: se bajó a 0 y `top=7` |
| Simon Willison, Hugging Face, GitHub Blog IA, Microsoft Foundry | OK |
| Google Developers Blog | **Descartada**: el feed no publica fechas |
| OpenAI News, Google DeepMind, Google IA, MIT Tech Review IA, Ars Technica IA, The Verge IA, TechCrunch IA | OK |
| Xataka IA, Hipertextual (en español) | OK (Hipertextual filtrado por palabras de IA) |
| Genbeta (en español) | OK, filtrado por palabras de programación |
| Hacker News por Algolia (varias búsquedas) | OK |
| Lobsters, GitHub Blog, Stack Overflow Blog, InfoQ | OK |
| Martin Fowler, ByteByteGo, Pragmatic Engineer, Netflix TechBlog, Cloudflare | OK |
| Get on Board, Remotive, HN "Who is hiring?" | OK (avisos para métricas) |
| Jonathan Stark | **Descartada**: 404 |
| Indie Hackers | **Descartada**: 500 / sin feed |
| Kalzumeus (Patrick McKenzie) | OK, agregada para freelance (publica poco) |
| DEV `freelance`/`business`, `career`/`beginners`, `spanish`/`espanol` | OK |

Total: 45 fuentes habilitadas, al menos 3 por sección.

## Sitio

- Sin framework ni build: HTML + CSS + JS con módulos ES y un router por hash (`#/hoy`, `#/explorar?...`), así funciona bajo la subruta de GitHub Pages sin configuración de servidor.

## Primera prueba real con Gemini (2026-12-08)

- Límites del nivel gratuito informados por el usuario en AI Studio: `gemini-3.8-flash` 5 RPM, 250K TPM, 20 RPD; `gemini-3.5-flash-lite` 15 RPM, 250K TPM, 500 RPD.
- Topes: 13 s entre llamadas (5 RPM), Flash con tope propio de 18 por día de cuota (margen de 2) y Lite con 400. Tope por ejecución diaria 20, semanal 6, total por día de cuota 60.
- La clasificación (muchas llamadas cortas) usa primero Lite (`ai.classifyModels`); los resúmenes, la conclusión y el semanal usan primero Flash. Lotes de clasificación de 30.
- Gemini rechazó el esquema de clasificación por "too many states": los esquemas ya no llevan `maxItems` ni rangos numéricos; `AiOutputValidator` aplica todos los límites.
- Un 5xx o un corte de red se reintenta una vez en el mismo modelo tras 30 s. Una pregunta fallida no apaga la IA; dos seguidas sí. Si falla un lote, se conservan las clasificaciones y resúmenes ya validados.
- El detector de enlaces daba falsos positivos con "ASP.NET": los dominios sin esquema solo cuentan con el TLD en minúscula.
- Con Gemini saturado, Flash tardó hasta 2 minutos por lote: el workflow diario tiene 45 minutos de límite.
- Revisión de la primera edición real (5 noticias): resúmenes fieles a los títulos y extractos, números verificados contra la fuente, tono rioplatense correcto, sin relleno ni exageraciones. Ninguna salió como imprescindible, lo que es coherente con un día sin noticias críticas de .NET. Quedaron pocas noticias por los rechazos del detector de enlaces, ya corregido.
- El feed de DeepMind llega comprimido con gzip: los clientes HTTP de fuentes descomprimen automáticamente.

## Alertas de seguridad de dependencias (2026-12-10)

- Microsoft publicó dos alertas altas para `System.Text.Json` 11.0.0 (CVE-2026-128145 y CVE-2026-136570). Con `TreatWarningsAsErrors`, el aviso NU1903 frenó el build de la edición diaria. Se actualizó a 11.0.1 (vía `Microsoft.Extensions.Hosting` y `System.ServiceModel.Syndication` 11.0.1).
- Los workflows de datos compilan con `-p:DevRadarDataRun=true`, que deja NU1901-NU1904 como advertencias: una alerta publicada de noche no puede dejar el día sin edición. El CI sigue tratándolas como error, así que la alerta pone el CI en rojo y se actualiza la dependencia.
- GitHub no disparó ningún horario programado el 2026-12-10 (hubo incidentes en sus servicios) y los del 9 corrieron con horas de demora. Hay 4 horarios diarios; si ninguno corre, se lanza a mano.
