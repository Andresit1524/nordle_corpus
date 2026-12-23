# Procesador de dataset de Ñordle
Procesador de corpus en español escrito en **Rust** (sin dependencias externas) para generar listas de palabras de 5 letras y sus frecuencias, pensado para Ñordle (repo privado).

## Cómo funciona
1. Cada archivo `.txt` dentro de `corpus/` se divide en rangos de bytes alineados a saltos de línea (`\n`) para repartir el trabajo entre los núcleos disponibles sin cortar palabras.
2. Cada hilo lee su rango en bloques de 4 MB, captura palabras compuestas únicamente por letras del alfabeto español (`a-z`, `A-Z`, `áéíóúüñÁÉÍÓÚÜÑ`) de longitud exacta `WORD_LETTERS`, las pasa a minúscula y quita tildes/diéresis conservando la `ñ`.
3. **Fusión y filtrado:** los diccionarios locales de cada hilo se fusionan al final y se filtran según `MIN_FREQ`.
4. **Exportación:** genera los archivos de salida en la raíz del proyecto.

## Archivos de salida

| Archivo              | Descripción                                                                                   |
| -------------------- | --------------------------------------------------------------------------------------------- |
| `count.json`         | Conteo de frecuencias por palabra.                                                            |
| `words.txt`          | Todas las palabras válidas encontradas recortadas por frecuencia mímima, en orden alfabético. |
| `eligible_words.txt` | Las `ELIGIBLE_WORDS` palabras más frecuentes, en orden alfabético.                            |

## Configuración
Los parámetros se ajustan directamente en las constantes al inicio de [`main.rs`](src/main.rs):

- `WORD_LETTERS`: longitud exacta de las palabras a capturar (por defecto `5`).
- `ELIGIBLE_WORDS`: cantidad de palabras más frecuentes a incluir en `eligible_words.txt`.
- `MIN_FREQ`: frecuencia mínima para conservar una palabra.
- `CORPUS_PATH`: carpeta con los archivos `.txt` de entrada (por defecto `corpus`).

## Uso
Coloca tus archivos del corpus en un `.txt` dentro de `corpus/` y ejecuta en modo Release:

```bash
cargo run --release
```

Usa texto llano para evitar colar palabras claves de XML o algún lenguaje de marcado. El dataset usado para los resultados de este repo es [Plaintext Wikipedia Spanish](https://huggingface.co/datasets/ffatty/plaintext-wikipedia-full-spanish) de HuggingFace.
