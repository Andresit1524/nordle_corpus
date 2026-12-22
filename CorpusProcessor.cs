using System.Collections.Concurrent;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

[JsonSerializable(typeof(Dictionary<string, int>))]
internal partial class CorpusJsonContext : JsonSerializerContext { }

public class CorpusProcessor
{
    // Cantidad de líneas por fragmento (chunk)
    private const int CHUNK_LINES = 1000;
    // Cantidad de letras por palabra
    private const int WORD_LETTERS = 5;
    // Cantidad de palabras comunes a hacer elegibles
    private const int ELEGIBLE_WORDS = 3000;
    // Regex para buscar una palabra de la longitud dada
    private static readonly Regex wordRegex = new($@"\b[a-zA-ZáéíóúüñÁÉÍÓÚÜÑ]{{{WORD_LETTERS}}}\b", RegexOptions.Compiled);

    // Ruta del corpus
    private const string corpusPath = @"corpus";

    // Configuración JSON
    private static readonly JsonSerializerOptions jsonSerializerOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    private static readonly CorpusJsonContext jsonContext = new(jsonSerializerOptions);
    // Configuración de paralelización
    private static readonly ParallelOptions parallelOptions = new() { MaxDegreeOfParallelism = Environment.ProcessorCount };

    public static void Main()
    {
        ConcurrentDictionary<string, int> finalDict = [];

        foreach (string file in Directory.EnumerateFiles(corpusPath, "*.txt"))
        {
            Console.WriteLine($"[Procesando] {file}");
            ProcessFile(file, finalDict);
            Console.WriteLine($"[Terminado] {file}");
        }

        Export(finalDict);
    }

    /// <summary>
    /// Lee un archivo en bloques, cuenta las palabras en paralelo en memoria y las suma al diccionario final
    /// </summary>
    private static void ProcessFile(string path, ConcurrentDictionary<string, int> finalDict)
    {
        long processedChunks = 0;
        Parallel.ForEach(
            File.ReadLines(path).Chunk(CHUNK_LINES),
            parallelOptions,
            localInit: () => new Dictionary<string, int>(),
            body: (lines, _, localCount) =>
            {
                foreach (string line in lines)
                {
                    foreach (Match match in wordRegex.Matches(line))
                    {
                        string word = NormalizeWord(match.Value);
                        localCount[word] = localCount.GetValueOrDefault(word) + 1;
                    }
                }

                // Indica progreso
                long done = Interlocked.Increment(ref processedChunks);
                if (done % 50 == 0)
                {
                    Console.WriteLine($"[Progreso] {done * CHUNK_LINES:N0} líneas procesadas...");
                }

                return localCount;
            },
            localFinally: localCount =>
            {
                foreach (var (word, count) in localCount)
                {
                    finalDict.AddOrUpdate(word, count, (_, existing) => existing + count);
                }
            }
        );
    }

    /// <summary>
    /// Ordena y exporta count.json, words.txt y eligible_words.txt
    /// </summary>
    private static void Export(ConcurrentDictionary<string, int> finalDict)
    {
        // Ordena el contador (alfabeticamente) y lo serializa
        Dictionary<string, int> sortedDict = finalDict
            .OrderBy(kv => kv.Key)
            .ToDictionary(kv => kv.Key, kv => kv.Value);

        string finalJson = JsonSerializer.Serialize(sortedDict, jsonContext.DictionaryStringInt32);
        File.WriteAllText("count.json", finalJson);
        Console.WriteLine("[Compilado] Terminada la compilación de resultados");

        // Exporta las listas (ambas en orden alfabético)
        var eligibleWords = sortedDict
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key)
            .Select(kv => kv.Key)
            .Take(ELEGIBLE_WORDS)
            .Order();

        File.WriteAllLines("words.txt", sortedDict.Keys);
        File.WriteAllLines("eligible_words.txt", eligibleWords);
        Console.WriteLine("[Exportado] Generados words.txt y eligible_words.txt");
    }

    /// <summary>
    /// Normaliza una palabra (quita acentos y pasa a minúscula) conservando la Ñ
    /// </summary>
    /// <param name="word">Palabra a procesar</param>
    /// <returns>Palabra normalizada</returns>
    private static string NormalizeWord(string word)
    {
        return word.ToLowerInvariant()
            .Replace('á', 'a')
            .Replace('é', 'e')
            .Replace('í', 'i')
            .Replace('ó', 'o')
            .Replace('ú', 'u')
            .Replace('ü', 'u');
    }
}
