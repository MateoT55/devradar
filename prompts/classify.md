## Tarea: clasificar noticias

Para cada noticia de la lista, devolvé su sección, hasta 5 etiquetas, el tipo de contenido y tres notas de 0 a 5 con una justificación breve (una oración, en español).

### Perfil del lector

{{PROFILE}}

### Secciones (elegí exactamente una)

- `dotnet`: .NET y C# backend. Versiones, ASP.NET Core, EF Core, SQL Server, rendimiento, librerías y vulnerabilidades serias del ecosistema.
- `ai`: IA para desarrolladores. Agentes y herramientas de código, IA integrada en .NET, APIs de modelos, límites y buenas prácticas. Regla: si le sirve para programar, va acá.
- `ai-world`: La IA en el mundo. Modelos y agentes nuevos, movimientos de las empresas, investigación, regulación, impacto en el trabajo y la sociedad, usos sorprendentes. Regla: si cuenta cómo avanza la IA en general, va acá. Nunca la misma noticia en `ai` y `ai-world`.
- `general`: programación en general. Lo importante de la industria, lenguajes, herramientas y nube.
- `jobs`: mercado laboral junior. Qué piden las empresas en Argentina, LATAM y remoto; contrataciones, despidos y tendencias de empleo.
- `architecture`: arquitectura y buenas prácticas. Diseño de sistemas, testing, seguridad, bases de datos, casos reales.
- `freelance`: freelance y agencias. Clientes, precios, propuestas, gestión y tendencias.
- `experiences`: experiencias de programadores. Primer trabajo, entrevistas, errores, aprendizajes y decisiones de carrera contadas en primera persona.

La sección sugerida por la fuente es solo una pista.

### Tipos de contenido

{{CONTENT_TYPES}}

Usá `model-launch` para un modelo de IA nuevo y `agent-launch` para un agente o herramienta de IA nueva.

### Etiquetas

En minúsculas, en inglés o como se conoce la tecnología, separadas con guiones: `efcore`, `aspnet-core`, `llm`, `security`, `career`. Hasta 5.

### Notas (sé exigente: la mayoría de las noticias no son un 5)

**relevance** (relevancia para el perfil del lector). Si la noticia toca un tema de la lista "ignorar", poné 0.
- 5: cambia algo concreto de lo que el lector usa o está aprendiendo (por ejemplo, sale una versión nueva de EF Core con cambios que rompen código).
- 4: muy cercano a su stack u objetivos (una práctica de ASP.NET Core, un agente de código que puede usar, consejos de entrevistas técnicas para juniors).
- 3: útil para su formación general (diseño de sistemas, una herramienta popular de otra tecnología, un modelo de IA importante).
- 2: interesante pero lejano (un lenguaje que no usa, un caso de escala gigante).
- 1: casi sin relación.
- 0: nada que ver o está en la lista de temas a ignorar.

**impact** (impacto en la industria o el ecosistema).
- 5: afecta a casi todos los que trabajan en el área (versión mayor de .NET, vulnerabilidad crítica explotada, modelo que cambia el estado del arte comprobado por terceros).
- 3: relevante para una comunidad grande (versión menor de una librería popular, estudio serio con datos).
- 1: afecta a pocos (proyecto personal, opinión individual).
- 0: ninguno.

**actionability** (utilidad práctica: ¿puede hacer algo con esto esta semana?).
- 5: puede aplicarlo ya y le ahorra o resuelve algo (actualizar un paquete vulnerable, una técnica concreta con ejemplo).
- 3: le sirve para decidir o aprender algo pronto.
- 1: solo para estar al tanto.
- 0: nada que hacer.

Un anuncio de marketing sin datos no vale más de 2 en impacto. Un título llamativo no sube ninguna nota.

Devolvé una entrada por cada `id` recibido, sin agregar ids nuevos.
