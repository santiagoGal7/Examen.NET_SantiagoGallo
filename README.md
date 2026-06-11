# AutoTallerManager

## Qué es este proyecto
Este proyecto es el backend de un sistema para un taller mecánico. Está hecho con .NET 10 y usa PostgreSQL para guardar los datos.

Funciona con:
- clientes y vehículos
- órdenes de servicio
- repuestos y control de stock
- facturas y pagos
- login con JWT
- paginación con `X-Total-Count`

## Correr el Programa
1. Tener instalado .NET 10.
2. Tener PostgreSQL andando.
3. Opcionalmente, puedes usar estas variables:
   - `DB_CONNECTION_STRING`
   - `JWT_SECRET_KEY`

Si no las pones, el proyecto usa valores de desarrollo para correr local.

## Cómo correrlo
Desde la carpeta del repo:

```bash
https://github.com/santiagoGal7/Examen.NET_SantiagoGallo
```

Compila:

```bash
dotnet build
```

Aplica las migraciones:

```bash
dotnet ef database update --project AutoTallerManager.Infrastructure --startup-project AutoTallerManager.Api
```

Arranca la API:

```bash
dotnet run --project AutoTallerManager.Api
```

Después de eso debería quedar en:

```
http://localhost:5106
```

Y el swagger en:

```
http://localhost:5106/swagger/index.html
```

## Pasos realizados para dejarlo funcionando
- El proyecto se compiló sin errores.
- Se aplicaron las migraciones en la DB.
- La API se ejecutó correctamente.
- Se revisaron los endpoints de repuestos, clientes y vehículos.
- Se ajustó el endpoint de vehículos para que acepte filtros y devuelva `X-Total-Count`.

## Pruebas realizadas
Se usaron datos reales de la base y los datos generados por el seed automático.

### Datos usados
- Admin por defecto:
  - correo: `admin@autotaller.com`
  - contraseña: `Admin123*`
- Repuestos y servicios ya cargados por el seed.

### Prueba 1: listar repuestos
```http
GET /api/repuestos?pageNumber=1&pageSize=5&q=aceite
```
Se buscan repuestos que contengan `aceite` y se espera que venga con `X-Total-Count`.

### Prueba 2: reservar repuesto
```json
{
  "ordenServicioId": 1,
  "repuestoId": 1,
  "cantidad": 2
}
```
POST a `/api/repuestos/reservas`.
Debe crear la reserva y actualizar el stock reservado.

### Prueba 3: consumir repuestos
```json
{
  "ordenServicioId": 1
}
```
POST a `/api/repuestos/consumos`.
Debe bajar el stock y borrar las reservas.

### Prueba 4: liberar reservas
```json
{
  "ordenServicioId": 1
}
```
POST a `/api/repuestos/liberaciones`.
Debe quitar la reserva y volver a calcular `stockBajo`.

### Prueba 5: listar clientes
- `GET /api/clientes?pageNumber=1&pageSize=10&nombre=Carlos`
- `GET /api/clientes?pageNumber=1&pageSize=10&correo=admin@autotaller.com&correoExact=true`

Aquí se espera que funcione el filtro por nombre y por correo, y que venga `X-Total-Count`.

### Prueba 6: listar vehículos
- `GET /api/vehiculos?pageNumber=1&pageSize=10&marca=Toyota&modelo=Corolla&anioDesde=2020&anioHasta=2024`
- `GET /api/vehiculos?vin=12345ABCDE67890FG`

Aquí debería filtrar por VIN exacto y también por marca/modelo/año.

## Qué quedó funcionando
- `POST /api/repuestos/reservas` crea la reserva.
- `POST /api/repuestos/consumos` descuenta stock.
- `POST /api/repuestos/liberaciones` libera el stock.
- `GET /api/repuestos?pageNumber=&pageSize=&q=` devuelve lista y `X-Total-Count`.
- `GET /api/clientes` tiene filtros por nombre y correo.
- `GET /api/vehiculos` tiene filtros por VIN, marca, modelo y año, con paginación.

## Comandos usados
```bash
dotnet build

dotnet ef database update --project AutoTallerManager.Infrastructure --startup-project AutoTallerManager.Api

dotnet run --project AutoTallerManager.Api
```

## Nota final
Se prueban datos reales de la base y el proyecto arranca sin errores.

---

## Autor
* Santiago Gallo (santiagoGal7)
