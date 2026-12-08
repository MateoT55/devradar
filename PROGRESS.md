# Progreso

## Fases

- [x] **1. Base**: solución .NET 10, configuración, esquemas, `CLAUDE.md`, workflows.
- [x] **2. Fuentes**: 6 adaptadores, verificación real (45 fuentes activas), normalización y deduplicación.
- [x] **3. Edición sin IA**: prefiltro, puntaje, almacenamiento atómico, edición básica de punta a punta (`daily --no-ai`).
- [x] **4. IA**: primera edición real con Gemini (2026-12-08), revisada contra las fuentes. Ajustes de cuota, modelos por tarea, reintentos ante 503, esquemas simples y detector de enlaces (ver `docs/DECISIONES.md`).
- [x] **5. Sitio**: 7 pantallas, PWA con service worker (datos primero de la red), temas, guardadas con exportar/importar, 35 tests de Playwright en 360 px y PC.
- [x] **6. Semanal y mercado laboral**: informe desde las ediciones guardadas, tendencias con 2+ fuentes y dirección calculada en C#, métricas laborales, modo básico y semana parcial.
- [x] **7. Publicación**: repositorio público, GitHub Pages con origen Actions, secreto `GEMINI_API_KEY` cargado, CI verde, `daily.yml` y `weekly.yml` corridos a mano en GitHub.
- [x] **8. Revisión final**: criterios de aceptación abajo, Lighthouse, historial sin secretos.

## Criterios de aceptación (sección 15)

| Criterio | Estado | Evidencia |
|---|---|---|
| Sitio público en PC y 360 px | Cumple | <https://mateot55.github.io/devradar/> responde 200; Playwright corre en 360x780 y 1366x900 en cada CI |
| `daily.yml` y `weekly.yml` corrieron y publicaron | Cumple en parte | Los dos corrieron bien en GitHub. El semanal publicó `2026-W50` con IA. El diario no tuvo nada nuevo que publicar (la edición de hoy ya estaba hecha con IA, y no repetirla es lo esperado). La primera edición diaria generada en GitHub sale con la corrida programada del 2026-12-09 |
| 20+ fuentes activas, 2+ por sección | Cumple | 45 activas, al menos 3 por sección (`check-sources`, tabla en `docs/DECISIONES.md`) |
| Resumen, motivo, acción, nivel y enlace que funciona | Cumple | Las 5 noticias del 2026-12-08 tienen todo; los 5 enlaces responden 200 |
| Edición revisada contra sus fuentes | Cumple | Kernel Linux: versiones, CVE, autor y año coinciden con oss-security. HashiCorp: "pausaron" exageraba "restricciones"; corregido a mano y agregada una regla al estilo |
| Estilo 6.1 | Cumple | Claro, rioplatense sin muletillas, analogías solo donde suman, sin humor en las noticias de seguridad |
| `ai-world` real y distinto de `ai` | Sin verificar | La edición del 2026-12-08 no tuvo noticias de `ai-world` (5 publicadas por rechazos del detector de enlaces, ya corregido). Hay que mirarlo en las próximas ediciones |
| 1.000 palabras diaria, 2.500 semanal | Cumple | 878 y 510 |
| Repetir no duplica ni gasta llamadas | Cumple | `daily.yml` a mano: 0 llamadas, sin commit; tests de idempotencia |
| Con una fuente caída sale igual | Cumple | Corrida con DeepMind caído (44/1) publicó igual |
| Sin Gemini sale la básica con aviso | Cumple | Corridas con 503 en los dos modelos dejaron la edición básica con su aviso; tests |
| `profile.json` cambia la selección | Cumple | Test `Changing_the_profile_changes_the_selection` |
| Filtros, búsqueda, guardadas, exportación, temas, sin conexión | Cumple | 35 tests de Playwright |
| Sin secretos ni datos personales en el repo | Cumple | Búsqueda en todo el historial (`git log -p --all`): sin claves ni mails; autor de commits "DevRadar" con mail noreply |
| Tests y Lighthouse | Cumple | 103 tests .NET y 35 de Playwright. Lighthouse móvil sobre el sitio publicado: rendimiento 99, accesibilidad 100, buenas prácticas 100 (SEO 60 por el `noindex`, que es intencional) |
| Sin servicios pagos ni tarjeta | Cumple | GitHub Actions y Pages gratis en repos públicos; clave de AI Studio en un proyecto sin facturación (creada por el usuario) |

## Próximo paso

Mirar la corrida programada del 2026-12-09 (06:17 ART): que publique una edición con IA de 8 a 10 noticias y que aparezca `ai-world`.
