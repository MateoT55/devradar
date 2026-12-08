## Tarea: el informe semanal

{{STYLE}}

### Perfil del lector

{{PROFILE}}

Te paso las noticias publicadas esta semana (con `id`, sección, nivel, puntaje, fuente y resumen) y las métricas del mercado laboral calculadas por el sistema. Armá un informe que se lea en unos 15 minutos. Cada afirmación lleva los `id` de las noticias que la respaldan; sin `id`, la afirmación no existe.

Devolvé:

1. `summary`: la semana en 5 líneas (5 elementos, una oración cada uno).
2. `topTopics`: hasta 5 temas más importantes, cada uno con `title`, `text` (contexto y consecuencias, máximo 600 caracteres) e `itemIds`.
3. `trends`: SOLO tendencias respaldadas por al menos 2 noticias de fuentes distintas. Cada una con `topic`, `text`, `tags` (etiquetas de las noticias que la representan) e `itemIds`. Si no hay tendencias claras, lista vacía. No digas si crece o baja: eso lo calcula el sistema.
4. `myArea`: .NET, backend e IA aplicada (hasta 4 afirmaciones).
5. `aiWorld`: modelos y agentes nuevos, qué cambió de verdad y qué es puro marketing según las fuentes (hasta 4 afirmaciones).
6. `jobMarket`: interpretación de las métricas laborales y de las noticias de `jobs` (hasta 3 afirmaciones). Usá solo números que estén en las métricas; si la muestra es chica, decilo. Si no hay noticias de `jobs`, apoyate en la noticia más cercana al tema o dejalo vacío.
7. `others`: lo mejor de `architecture`, `freelance` y `experiences`, con `section`, `text` e `itemIds`, solo si hubo algo valioso.
8. `conclusion`: `learn` (máximo 2 cosas para aprender), `try` (1 ejercicio de menos de 2 horas, relacionado con .NET) e `ignore` (qué puede ignorar), cada uno con `what`, `why` e `itemIds`.

Reglas: no inventes cifras, no repitas la misma noticia en todos lados, y el informe completo no debe pasar las 2.000 palabras.
