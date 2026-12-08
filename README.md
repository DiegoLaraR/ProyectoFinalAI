# ProyectoFinalAI

Desarrollador de mazmorras roguelike en Unity. Usa Wave Function Collapse para aprender el estilo de mapas de ejemplo, Hill Climbing para optimizar el resultado e iniciativa mixta para que el usuario edite y bloquee celdas antes de regenerar.

Autor: Diego Lara. Tarea 3 de IA y PCG para videojuegos

Versión jugable: https://diegolarau.itch.io/tarea-3-desarrollador-de-roguelike

## Cómo funciona

1. Aprende de ejemplos: lee 10 mapas de ejemplo en CSV y extrae sus patrones de 3x3 celdas.
2. Genera un borrador: Wave Function Collapse arma un mapa nuevo combinando esos patrones, con el mismo estilo que los ejemplos.
3. Lo hace jugable: un reparador ajusta el borrador para que todas las habitaciones estén cerradas y tengan puerta, todo quede conectado y exista una sala del tesoro lejos del inicio.
4. Lo mejora: Hill Climbing hace pequeños cambios y se queda con los que mejoran la calidad del mapa.
5. El usuario decide: puedes pintar y bloquear las partes que te gustan; al regenerar, el programa rehace solo el resto.

## Instalación

1. Clona el repositorio
2. Ábrelo con Unity Hub
3. Abre la escena principal y presionar Play

## Uso

- Clic o arrastrar: seleccionar celdas
- Pintar celdas: aplica el terreno elegido
- Bloquear celda: fija la selección para que no cambie
- Regenerar: crea un mapa nuevo conservando lo bloqueado
- Panel derecho: cambia los parámetros y pulsa Aplicar datos