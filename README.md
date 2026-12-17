# Pulso Comercial Aurora

Aplicación web para dar seguimiento a la actividad y los resultados de un
equipo comercial. Construida con Next.js, TypeScript y Supabase.

## Puesta en marcha

1. Copia `.env.example` como `.env.local` y completa las claves de Supabase.
2. Ejecuta el contenido de `supabase/migrations/` en el SQL Editor de Supabase,
   en orden.
3. Instala dependencias con `npm install` y arranca con `npm run dev`.

## Comandos

- `npm run dev` — servidor de desarrollo en http://localhost:3000
- `npm run build` — compilación de producción
- `npm run lint` — revisión de estilo
- `npm test` — pruebas automáticas

## Correcciones

### BUG-001 — Las rutas de Pulso pierden el prefijo `/pulso` en IIS

**Estado** · Confirmado en Azure DEMO. Corrección implementada en la rama del issue y pendiente de validación en Azure DEMO.

**Entorno** · Versión ASP.NET Core del directorio `dotnet/`, publicada como subaplicación de IIS en `https://demo.ebicorp.tech/pulso`.

**Reproducción y evidencia**

1. Con el gerente importado todavía sin contraseña, solicitar `GET /pulso/`.
2. La aplicación devuelve `302 Found` con `Location: /configuracioninicial`. El navegador solicita esa ruta en la raíz del dominio y QA DevOps observa un `503`.
3. Al solicitar directamente `GET /pulso/configuracioninicial`, Pulso devuelve `200 OK`. El formulario está disponible dentro de la subaplicación.

**Resultado esperado** · El primer acceso debe devolver una redirección a `/pulso/configuracioninicial`. Los enlaces, formularios y redirecciones internos deben conservar la ruta base de Pulso.

**Causa e impacto** · La página de inicio usa `Redirect("/configuracioninicial")`, una ruta relativa a la raíz del dominio. El mismo patrón aparece en las redirecciones de alta y login, en los enlaces del menú y en el formulario de cierre de sesión. La salida de `/pulso` está confirmada. El origen exacto del `503` en la raíz del dominio queda sin determinar. Véanse [la página de inicio](dotnet/src/PulsoComercialAurora/Pages/Index.cshtml.cs), [el alta del gerente](dotnet/src/PulsoComercialAurora/Pages/ConfiguracionInicial.cshtml.cs) y [la navegación compartida](dotnet/src/PulsoComercialAurora/Pages/Shared/_Layout.cshtml).

### ISSUE-001 — Generar URLs internas respetando la ruta base de la aplicación

- **Bug relacionado** · [BUG-001](#bug-001--las-rutas-de-pulso-pierden-el-prefijo-pulso-en-iis)
- **Rama de trabajo** · `bugfix/bug-001-ruta-base-pulso`, creada desde `dotnet-iis-sqlserver`.
- **Estado** · Implementado. Pendiente de publicación y validación por QA DevOps.

**Propuesta técnica**

- Usar `RedirectToPage` para redirecciones a páginas Razor en el primer acceso, el alta del gerente, el login, los destinos por rol y el cierre de sesión. Revisar también los retornos posteriores a formularios cuando construyan URLs a la raíz.
- Usar `asp-page` para enlaces y formularios internos. Preservar el método `POST` y la protección antifalsificación en el cierre de sesión, así como los identificadores, parámetros de consulta y fragmentos de los enlaces de detalle y metas.
- Dejar que ASP.NET Core incorpore la ruta base de la solicitud al generar las URLs. Esto permite usar el mismo build bajo `/pulso` o en la raíz y mantiene la corrección en la aplicación, donde se generan tanto los encabezados `Location` como los enlaces y formularios.

El alcance es la navegación de la versión ASP.NET Core. QA DevOps puede validar el nuevo build con la base DEMO ya preparada, en la misma URL de aceptación.

**Criterios de aceptación en Azure DEMO**

- [ ] Desde `https://demo.ebicorp.tech/pulso`, con el gerente importado aún sin contraseña, la redirección llega a `/pulso/configuracioninicial` y el formulario responde `200 OK`.
- [ ] Completar el alta lleva a `/pulso/gerente`. Tras el alta, el formulario inicial deja de ofrecer la configuración del gerente.
- [ ] El inicio de sesión de gerente y vendedor lleva a su tablero correspondiente bajo `/pulso`. Un acceso sin sesión a una página protegida lleva al login de Pulso.
- [ ] El menú, el detalle de vendedor y las metas conservan `/pulso`, así como el identificador, el período y el fragmento `#ajuste` cuando corresponden.
- [ ] Al guardar metas o actividad, los retornos del formulario conservan `/pulso` y el período o la fecha seleccionados. El flujo se verifica también con un error de validación.
- [ ] Cambiar contraseña y cerrar sesión completan el flujo bajo `/pulso`. Tras cerrar sesión, una página protegida vuelve a requerir autenticación.
