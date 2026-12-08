# Progreso

## Fases

- [x] **1. Base**: solución .NET 10, configuración, esquemas, `CLAUDE.md`, workflows.
- [x] **2. Fuentes**: 6 adaptadores, verificación real (45 fuentes activas), normalización y deduplicación.
- [x] **3. Edición sin IA**: prefiltro, puntaje, almacenamiento atómico, edición básica de punta a punta (`daily --no-ai`).
- [ ] **4. IA**: cliente Gemini, prompts, validaciones y cuota están hechos y probados con un `IAiClient` falso. **Falta**: la clave real y la revisión manual de una edición completa.
- [ ] **5. Sitio**
- [ ] **6. Semanal y mercado laboral**: el comando y las métricas están hechos; faltan tests y la prueba con datos reales.
- [ ] **7. Publicación**
- [ ] **8. Revisión final**

## Próximo paso

Fase 5: el sitio estático con todas las pantallas, usando `data/daily/2026-12-08.json` (edición básica real).
