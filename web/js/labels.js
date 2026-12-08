export const SECTIONS = {
  dotnet: '.NET y C#',
  ai: 'IA para devs',
  'ai-world': 'IA en el mundo',
  general: 'Programación',
  jobs: 'Mercado laboral',
  architecture: 'Arquitectura',
  freelance: 'Freelance',
  experiences: 'Experiencias',
};

export const LEVELS = { must: 'Imprescindible', important: 'Importante', optional: 'Opcional' };

export const ACTIONS = {
  learn: 'Aprender',
  try: 'Probar',
  read: 'Leer',
  'keep-in-mind': 'Tener en cuenta',
  nothing: 'Nada por ahora',
};

export const CONTENT_TYPES = {
  release: 'Lanzamiento',
  'model-launch': 'Modelo nuevo',
  'agent-launch': 'Agente nuevo',
  security: 'Seguridad',
  tutorial: 'Tutorial',
  analysis: 'Análisis',
  opinion: 'Opinión',
  news: 'Noticia',
  research: 'Investigación',
  experience: 'Experiencia',
  'job-market': 'Empleo',
  'case-study': 'Caso real',
  tool: 'Herramienta',
  regulation: 'Regulación',
  discussion: 'Debate',
};

export const TREND = { up: 'Crece', same: 'Sigue igual', down: 'Baja', unknown: 'Sin datos previos' };

export const MODALITY = { remote: 'Remoto', hybrid: 'Híbrido', onsite: 'Presencial', unknown: 'Sin dato' };

export const PERIOD = { month: 'por mes', year: 'por año', hour: 'por hora' };

export const label = (map, key) => map[key] ?? key;
