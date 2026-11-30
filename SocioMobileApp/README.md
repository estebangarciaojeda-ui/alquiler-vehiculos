# AutoSpot Móvil (.NET MAUI) — RDA3

App Android **solo para el cliente final** de AutoSpot. Es un cliente HTTP de la API ya desplegada:
no modifica el backend, no está en ninguna solución del backend y no tiene consola de administración, carrito ni datos de prueba inventados.

- URL de la API: `https://alquiler-vehiculos-ijx3.onrender.com/api/v1/` (constante `BaseUrl` en `Services/ApiService.cs`).
- Navegación (Shell, sin TabBar): **Catálogo → Detalle → Voucher**, con el botón **Mis Reservas** en la barra. Inicio de sesión cuando la API responde 401.

## 2.1 Contrato real usado (leído del backend, sin editarlo)

| Función en la app | Método + ruta real | Campos del body / query | Forma de la respuesta |
| :--- | :--- | :--- | :--- |
| Listar catálogo | `GET /api/v1/vehiculos` | filtros opcionales (`ciudad`, `categoria`, …) | `[ {id, marca, modelo, precioPorDia, estadoOperativo, disponibleDesde, sucursal{…}} ]` |
| Detalle de un servicio | `GET /api/v1/vehiculos/{id}` | — | objeto vehículo |
| Disponibilidad (fechas) | `GET /api/v1/vehiculos?desde&hasta&incluirNoDisponibles=true` | `desde`, `hasta` (AAAA-MM-DD) | lista con `disponibleEnFechas`, `disponibleDesde`, `alternativas` |
| Iniciar sesión / registrarse | `POST /api/v1/cuentas/login` · `POST /api/v1/cuentas/registro` | `{email, contrasena}` · `{nombre, email, contrasena}` | `{id, email, nombre}` + cookie `cliente_session` |
| Crear reserva | `POST /api/v1/reservas` (requiere la cookie de sesión) | `vehiculoId, fechaRecogida, horaRecogida, fechaDevolucion, horaDevolucion, nombreCliente, email, telefono, identificacion?, pago{numero, vencimiento, cvv}` | reserva con `id`, `codigo` (AS-XXXXXX), `estado`, `total` |
| Listar mis reservas | `GET /api/v1/reservas?email=` (correo de la sesión, de `GET /api/v1/cuentas/yo`) | `email` | `[ reserva ]` |
| Cancelar reserva | `PATCH /api/v1/reservas/{id}/cancelar` | — | reserva con `estado: CANCELADA` y `reembolso` |

Notas:
- La API de autos no expone fotos: la app muestra un ícono de marcador de posición.
- Los días se calculan como el backend (`calcularDias`): diferencia entre fechas de calendario. El total que vale es el que devuelve el servidor.
- El cooldown de 2 h sale de la API (`estadoOperativo: EN_LIMPIEZA` + `disponibleDesde`); con `EN_MANTENIMIENTO` tampoco se puede reservar.
- La regla de 24 h se refleja en la app, pero la decisión final es del backend.
- La cabecera `Idempotency-Key` se envía en cada reserva y se reutiliza en los reintentos. Además, el botón se deshabilita mientras la petición está en curso, así que un doble toque no crea dos reservas.
- Lectura con timeout de 60 s porque el servidor gratuito tarda en despertar; reservas y cancelaciones, 45 s.

## Compilar (PowerShell, un comando por línea)

```powershell
cd SocioMobileApp
dotnet restore
dotnet build -f net10.0-android
dotnet publish -f net10.0-android -c Release -p:AndroidPackageFormat=apk
```

El APK queda en `bin\Release\net10.0-android\publish\` (archivo `*-Signed.apk`).
