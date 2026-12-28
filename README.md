# Mandarina

[![CI](https://github.com/miguelacaceresrios/mandarina/actions/workflows/ci.yml/badge.svg)](https://github.com/miguelacaceresrios/mandarina/actions/workflows/ci.yml)

Páginas web para negocios que el dueño cambia solo. Toca un precio en su propia página, lo escribe y publica. Un solo sistema atiende a todos los clientes, cada uno con su dominio.

![Editor: el precio de una pizza se cambia sobre la carta](docs/editor.webp)

**Stack:** .NET 10 · Razor Pages · Dapper · PostgreSQL 17 · JavaScript sin librerías.

## Qué puede hacer el dueño

- Cambiar textos, precios, fotos y horarios sobre la página, desde el computador o el celular.
- Mover, esconder, agregar y deshacer secciones: portada, texto, lista con precios, fotos, horario y contacto.
- Elegir color, fondo y letra. Cualquier color queda legible: el contraste se calcula y se corrige.
- Volver a cualquier publicación anterior. Nada sale hasta que publica.

Quien vende el servicio crea el sitio con tres puntos de partida (comida, servicios o tienda), conecta el dominio y le manda al dueño un enlace para que ponga su contraseña.

![Sitio de ejemplo](docs/sitio.webp)

## Levantarlo

```bash
cp .env.example .env     # define las tres claves
docker compose up -d --build
```

Abre http://localhost:8080 y entra con `ADMIN_EMAIL` y `ADMIN_PASSWORD`. El ejemplo está en `/s/horno-norte`; es un negocio inventado.

En producción pon `DEMO=false` y un proxy con HTTPS delante (Caddy, por ejemplo) que conserve el encabezado `Host`: con él se decide qué sitio mostrar.

## Decisiones

- **El sitio es un documento, no veinte tablas.** Se guarda entero en `jsonb`: publicar es copiarlo y volver atrás es traer la copia. Un [modelo cerrado](src/Mandarina.Core/SiteContent.cs) rechaza lo que no conoce.
- **Una sola plantilla.** El editor le pide al servidor que pinte y recibe la misma vista que ve el público. No hay una segunda versión en JavaScript que se desactualice.
- **Dos pestañas no se pisan.** Cada guardado dice de qué versión parte. Si otra pestaña guardó antes, avisa y no escribe encima.
- **El dueño escribe datos, nunca código.** Todo se escapa, los colores se validan antes de entrar a la hoja de estilos y la política de seguridad no permite scripts ajenos.
- **Las fotos se reconocen por sus bytes** y se achican en el navegador, lo que también les quita la ubicación. Van en la base: una copia de seguridad guarda el sitio completo.
- **En el dominio de un cliente solo existe su sitio.** El acceso y el panel no responden ahí.

## Pruebas

```bash
dotnet test tests/Mandarina.Core.Tests
dotnet test tests/Mandarina.IntegrationTests     # necesita Docker: usa PostgreSQL real

# El editor en un navegador, con el sistema levantado
cd e2e && npm ci && npx playwright install chromium
ADMIN_EMAIL=… ADMIN_PASSWORD=… npm test
```

Entre otras cosas comprueban que diez guardados a la vez dejan pasar uno solo, que un dueño no llega al sitio de otro, que una invitación sirve una vez y que las pantallas cumplen con axe.

## Lo que todavía no hace

No envía correos (la invitación se copia y se manda a mano), no cobra la mensualidad y no recupera contraseñas sin ayuda del administrador, que puede generar otro enlace.

## Licencia

[MIT](LICENSE) © 2026 Miguel Ángel Cáceres Ríos. Las fuentes tienen licencia OFL ([textos](src/Mandarina.Web/wwwroot/fonts)).
