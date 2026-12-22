# Sistema de procesamiento
El trabajo de procesamiento va de la siguiente manera:

## Preprocesamiento
1. Se segmenta el texto por secciones con cierta cantidad de palabras, desde el corpus, y se externaliza en archivos auxiliares
2. Luego, se leen los archivos en paralelo usando `Task` de C#, se procesa cada archivo y se capturan las tareas cuando acaban

## Fusión y ordenamiento
1. Por cada chunk, se leen las palabras de 5 letras usando regex, se normalizan (quitar tildes y pasar a minúsculas). Luego se adjuntan a un JSON que hace un conteo de frecuencias
2. Se fusionan los JSON de todos los chunks en uno solo
3. Usamos las frecuencias para sacar las palabras más frecuentes
4. Sacamos dos archivos finales: uno de palabras válidas (todas las encontradas) y otra de elegibles (las más frecuentes), ordenados alfabéticamente. La frecuencia deja de tener uso acá
