# Progreso

## Fases

- [x] **1. Base**: solución .NET 10, configuración, esquemas, `CLAUDE.md`, workflows.
- [x] **2. Fuentes**: 6 adaptadores, verificación real (45 fuentes activas), normalización y deduplicación.
- [x] **3. Edición sin IA**: prefiltro, puntaje, almacenamiento atómico, edición básica de punta a punta (`daily --no-ai`).
- [ ] **4. IA**: cliente Gemini, prompts, validaciones y cuota están hechos y probados con un `IAiClient` falso. **Falta**: la clave real y la revisión manual de una edición completa.
- [x] **5. Sitio**: 7 pantallas, PWA con service worker (datos primero de la red), temas, guardadas con exportar/importar, 35 tests de Playwright en 360 px y PC.
- [x] **6. Semanal y mercado laboral**: informe desde las ediciones guardadas, tendencias con 2+ fuentes y dirección calculada en C#, métricas laborales (muestras chicas, monedas separadas), modo básico y semana parcial. Probado en seco con datos reales.
- [ ] **7. Publicación**
- [ ] **8. Revisión final**

## Próximo paso

Necesito al usuario para:

1. Crear la clave de Gemini en Google AI Studio (proyecto sin facturación) y cargarla con `dotnet user-secrets set GEMINI_API_KEY ... --project src/DevRadar.Pipeline`.
2. Instalar `gh` (`winget install GitHub.cli`), hacer `gh auth login` y confirmar el nombre del repositorio público.

Después: fase 4 con la clave real (edición completa revisada contra las fuentes), fase 7 (publicar) y fase 8.
