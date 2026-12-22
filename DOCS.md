# Sistema de procesamiento
El trabajo de procesamiento va de la siguiente manera:

## Preprocesamiento
1. Se segmenta el texto por secciones con cierta cantidad de palabras, desde el corpus, y se externaliza en archivos auxiliares. Esta es una primer utilidad
2. En otra, se leen los archivos en paralelo usando `Task` de C#, se procesa cada archivo y se capturan las tareas cuando acaban
3. El objetivo final es obtener un archivo de conteo (pares texto-cuenta en JSON) de todas las palabras de 5 letras encontradas y normalizadas. Este es el preprocesamiento

## Fusión y ordenamiento
1. Se fusionan los JSON en uno solo
2. Usamos las cuentas para sacar las palabras más frecuentes
3. Sacamos dos archivos finales: uno de palabras válidas (todas las encontradas) y otra de elegibles (las más frecuentes), ordenados alfabéticamente. La frecuencia deja de tener uso acá
