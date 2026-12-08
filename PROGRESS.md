# Progreso

## Fases

- [x] **1. Base**: solución .NET 10, configuración, esquemas, `CLAUDE.md`, workflows.
- [x] **2. Fuentes**: 6 adaptadores, verificación real (45 fuentes activas), normalización y deduplicación.
- [x] **3. Edición sin IA**: prefiltro, puntaje, almacenamiento atómico, edición básica de punta a punta (`daily --no-ai`).
- [ ] **4. IA**: cliente Gemini, prompts, validaciones y cuota están hechos y probados con un `IAiClient` falso. **Falta**: la clave real y la revisión manual de una edición completa.
- [x] **5. Sitio**: 7 pantallas, PWA con service worker (datos primero de la red), temas, guardadas con exportar/importar, 35 tests de Playwright en 360 px y PC.
- [ ] **6. Semanal y mercado laboral**: el comando y las métricas están hechos; faltan tests y la prueba con datos reales.
- [ ] **7. Publicación**
- [ ] **8. Revisión final**

## Próximo paso

Fase 6: tests del informe semanal y métricas laborales; primer `weekly --no-ai` con datos reales.
