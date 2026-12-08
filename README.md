# DevRadar

Portal personal de noticias de programación. Todos los días junta publicaciones de más de 40 fuentes, descarta el ruido, resume en español lo que vale la pena y explica por qué importa. Los domingos arma un informe semanal con tendencias, datos del mercado laboral junior y conclusiones.

Pensado para un desarrollador backend junior en C#/.NET de Argentina: en 5 minutos por día sabés lo importante, y en 15 por semana entendés hacia dónde va tu área.

> Proyecto desarrollado con [Claude Code](https://claude.com/claude-code).

## Cómo funciona

No hay servidor ni base de datos. Un proceso programado genera archivos JSON y un sitio estático los muestra.

```mermaid
flowchart TD
    A[GitHub Actions<br/>06:17 y 07:47 ART todos los días<br/>domingo 18:23 el semanal] --> B[Pipeline en C# / .NET 10]
    subgraph B[Pipeline en C# / .NET 10]
      direction LR
      B1[Recolectar<br/>RSS, HN, DEV, GitHub, empleos] --> B2[Normalizar] --> B3[Deduplicar<br/>45 días] --> B4[Prefiltrar<br/>sin IA] --> B5[Clasificar<br/>Gemini] --> B6[Puntuar<br/>en C#] --> B7[Resumir<br/>Gemini] --> B8[Validar]
    end
    B --> C[(JSON versionados<br/>data/)]
    C --> D[GitHub Pages<br/>sitio estático + PWA]
    D --> E[PC y celular]
```

- **Recolectar**: RSS/Atom, Hacker News (API de Algolia), DEV, releases y alertas de seguridad de GitHub, y avisos de Get on Board, Remotive y "Who is hiring?" de HN. Máximo 5 fuentes en paralelo, 1 pedido por dominio, respeta `robots.txt`.
- **Deduplicar**: por URL canónica y por similitud de títulos. Si varias fuentes cubren lo mismo, queda la original y las demás como "También en".
- **Clasificar y resumir**: Gemini pone notas parciales (relevancia, impacto, utilidad) y escribe los resúmenes. **El puntaje lo calcula C#**, nunca la IA.
- **Validar**: se rechaza cualquier respuesta con ids inventados, enlaces, números que no están en la fuente o textos demasiado largos.
- **Si la IA no está**, sale igual una edición básica con los títulos originales, y la ejecución siguiente del día intenta completarla.

## El sitio

| Pantalla | Qué muestra |
|---|---|
| Hoy | La conclusión del día y las noticias por nivel: imprescindibles, importantes y opcionales (colapsadas) |
| Mi área | .NET e IA para programar de los últimos 7 días, por puntaje |
| IA en el mundo | Modelos, agentes, empresas y regulación, con filtro de lanzamientos |
| Semanal | El último informe y los anteriores, con índice |
| Explorar | Todo el historial con búsqueda y filtros (quedan en la URL) |
| Guardadas | Lo que marcaste para leer después |
| Perfil y estado | Tu perfil, salud de las fuentes, última actualización y uso de IA |

Leídas, guardadas y ocultas viven en el navegador de cada dispositivo (no se sincronizan). Desde "Guardadas" podés exportarlas a un JSON e importarlas en el otro dispositivo.

### Instalarlo en el celular

1. Abrí la URL del sitio en Chrome (Android) o Safari (iPhone).
2. Android: menú ⋮ → **Instalar app** (o "Agregar a pantalla principal"). iPhone: botón Compartir → **Agregar a inicio**.
3. La última edición que abriste se puede leer sin conexión.

## Personalizar

### Cambiar el perfil

Editá [`config/profile.json`](config/profile.json) (desde "Perfil y estado" hay un botón que abre el editor de GitHub). Cambiarlo alcanza para adaptar el portal a otra rama: lo que conocés, lo que aprendés, tus objetivos, las secciones prioritarias, temas a potenciar y temas a ignorar. Se aplica desde la próxima edición. Si algo está mal escrito, el pipeline lo dice con un mensaje claro y no corre.

### Agregar una fuente

1. Sumá una entrada en [`config/sources.json`](config/sources.json):

   ```json
   {
     "id": "mi-blog",
     "name": "Mi blog favorito",
     "type": "rss",
     "url": "https://ejemplo.com/feed.xml",
     "defaultSection": "architecture",
     "reliability": 0.7,
     "language": "en",
     "maxItems": 15,
     "enabled": true,
     "params": {}
   }
   ```

   Tipos: `rss`, `hackernews`, `devto`, `github-releases`, `github-advisories`, `jobs`. Secciones: `dotnet`, `ai`, `ai-world`, `general`, `jobs`, `architecture`, `freelance`, `experiences`.
2. Probala: `dotnet run --project src/DevRadar.Pipeline -- check-sources --id mi-blog`. Tiene que decir **OK** (responde, se lee y tiene contenido reciente).
3. Hacé commit. Para apagarla sin borrarla, `"enabled": false`.

### Ajustar el tono o las reglas de la IA

Los prompts están en [`prompts/`](prompts). El estilo ("como un amigo programador tomando unos mates") está en [`prompts/style.md`](prompts/style.md). Los modelos, límites, pesos del puntaje y umbrales, en [`config/settings.json`](config/settings.json).

## Lanzar una edición a mano

En GitHub: pestaña **Actions** → **Edición diaria** (o **Informe semanal**) → **Run workflow**. Marcá **force** para regenerar una edición que ya existe.

En tu PC:

```text
dotnet run --project src/DevRadar.Pipeline -- daily [--date AAAA-MM-DD] [--force] [--dry-run] [--no-ai]
dotnet run --project src/DevRadar.Pipeline -- weekly [--week AAAA-Www] [--force] [--dry-run] [--no-ai]
dotnet run --project src/DevRadar.Pipeline -- check-sources
dotnet run --project src/DevRadar.Pipeline -- validate
```

`--dry-run` no escribe nada. `--no-ai` prueba todo sin gastar cuota. Repetir el comando el mismo día no duplica noticias ni gasta llamadas.

Para usar la IA en local, la clave va en los secretos de usuario de .NET (nunca en un archivo del repo):

```text
dotnet user-secrets set GEMINI_API_KEY "tu-clave" --project src/DevRadar.Pipeline
```

## Qué revisar si un día no se actualiza

1. **¿Corrió el workflow?** Actions → Edición diaria. GitHub a veces demora u omite ejecuciones programadas; por eso hay un segundo intento a las 07:47. Si ninguno corrió, lanzalo a mano.
2. **¿Falló?** Abrí la ejecución: el resumen del job dice fuentes, candidatas, publicadas, llamadas a IA y errores. Si ni siquiera se pudo publicar la edición básica, el workflow queda en rojo y GitHub te avisa por mail.
3. **¿Salió "Edición básica"?** La IA no respondió o se terminó la cuota. Revisá el secreto `GEMINI_API_KEY` (Settings → Secrets and variables → Actions) y los límites en <https://aistudio.google.com/rate-limit>.
4. **¿Fuentes con problemas?** "Perfil y estado" muestra las que fallaron 5 veces seguidas. Probalas con `check-sources` y deshabilitalas o corregí la URL.
5. **¿GitHub desactivó los horarios?** En repositorios públicos, GitHub apaga los workflows programados tras 60 días sin actividad. El commit diario de datos lo evita, pero si pasó: Actions → elegí el workflow → **Enable workflow**.
6. **¿El sitio no cambió?** Fijate que el job "Publicar el sitio" haya corrido y que en Settings → Pages la fuente sea **GitHub Actions**.

## Desarrollo

Requisitos: .NET SDK 10 y Node 24 (solo para los tests del sitio).

```text
dotnet build -warnaserror
dotnet test                                   # xUnit: sin red ni Gemini real
node tools/build-site.mjs _site               # arma el sitio con los datos
cd tests/e2e && npm ci && npx playwright test # sitio en 360 px y en PC
```

Estructura: `src/DevRadar.Core` (reglas puras, sin red ni disco), `src/DevRadar.Pipeline` (fuentes, Gemini, almacenamiento, CLI), `web/` (sitio sin framework), `config/`, `prompts/`, `schemas/`, `data/`. Las decisiones de diseño están en [`docs/DECISIONES.md`](docs/DECISIONES.md).

## Privacidad, costos y respeto por los autores

- **Costo cero**: GitHub Actions y Pages gratis en repositorios públicos; Gemini en el nivel gratuito, con una clave de Google AI Studio en un proyecto sin facturación.
- En el nivel gratuito, Google puede usar lo que se le manda para mejorar sus productos. Por eso a Gemini solo le llega contenido público y un perfil genérico, sin datos personales.
- El sitio tiene `noindex` para no aparecer en buscadores. **No es una medida de privacidad**: el repositorio y el sitio son públicos.
- Se publican resúmenes propios y breves, siempre con enlace al original. No se guardan ni se muestran artículos completos.
- Sin Reddit, sin scraping de LinkedIn ni X, sin analíticas ni rastreadores.

## Ideas futuras

- Notificación opcional en el celular cuando hay una imprescindible (hoy queda fuera de alcance).
- Sincronizar guardadas entre dispositivos con un gist privado.
- Resumen en audio de la edición diaria.
