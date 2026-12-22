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
    private static readonly Regex wordRegex = new($@"\b\p{{L}}{{{WORD_LETTERS}}}\b", RegexOptions.Compiled);

    // Ruta del corpus
    private const string corpusPath = @"corpus";
    // Ruta de los chunks
    private const string chunksPath = @"chunks";
    // Ruta de los resultados
    private const string resultsPath = @"results";

    // Configuración JSON
    private static readonly JsonSerializerOptions jsonSerializerOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    private static readonly CorpusJsonContext jsonContext = new(jsonSerializerOptions);
    // Configuración de paralelización
    private static readonly ParallelOptions parallelOptions = new() { MaxDegreeOfParallelism = Environment.ProcessorCount };

    public static async Task Main()
    {
        await Preprocess();
        await Process();
        await Compile();
    }

    // TODO: returns

    /// <summary>
    /// Preprocesa la lista de archivos segmentando cada uno a un tamaño adecuado.
    /// </summary>
    /// <returns></returns>
    public async static Task Preprocess()
    {
        var filePaths = Directory.EnumerateFiles(corpusPath, "*.txt");
        Directory.CreateDirectory(chunksPath);

        await Parallel.ForEachAsync(filePaths, parallelOptions, (file, _) =>
        {
            Chunk(file);
            Console.WriteLine($"[Preprocesado] Terminado: {file}");
            return ValueTask.CompletedTask;
        });
    }

    /// <summary>
    /// Procesa la lista de chunks contando las palabras de cada uno y serializando a JSON
    /// </summary>
    /// <returns></returns>
    private static async Task Process()
    {
        var filePaths = Directory.EnumerateFiles(chunksPath, "*.txt");
        Directory.CreateDirectory(resultsPath);

        await Parallel.ForEachAsync(filePaths, parallelOptions, (file, _) =>
        {
            CountAndSerialize(file);
            Console.WriteLine($"[Procesado] Terminado: {file}");
            return ValueTask.CompletedTask;
        });
    }

    /// <summary>
    /// Fusiona los conteos de todos los JSON
    /// </summary>
    private static async Task Compile()
    {
        var filePaths = Directory.EnumerateFiles(resultsPath, "*.json");
        ConcurrentDictionary<string, int> finalDict = [];

        await Parallel.ForEachAsync(filePaths, parallelOptions, (path, _) =>
        {
            string json = File.ReadAllText(path);
            var countDict = JsonSerializer.Deserialize(json, jsonContext.DictionaryStringInt32);
            if (countDict is null) return ValueTask.CompletedTask;

            foreach (var (word, count) in countDict)
            {
                finalDict.AddOrUpdate(word, count, (_, existing) => existing + count);
            }

            return ValueTask.CompletedTask;
        });

        // Ordena el contador (alfabeticamente) y lo serializa
        Dictionary<string, int> sortedDict = finalDict
            .OrderBy(kv => kv.Key)
            .ToDictionary(kv => kv.Key, kv => kv.Value);

        string finalJson = JsonSerializer.Serialize(sortedDict, jsonContext.DictionaryStringInt32);
        File.WriteAllText("count.json", finalJson);
        Console.WriteLine("[Compilado] Terminada la compilación de resultados");

        // Exporta las listas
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
    /// Parte un archivo de texto por fragmentos del tamaño dado en archivos
    /// </summary>
    /// <param name="path">Ruta del archivo a procesar</param>
    private static void Chunk(string path)
    {
        int counter = 0;
        foreach (string[] lines in File.ReadLines(path).Chunk(CHUNK_LINES))
        {
            string baseName = Path.GetFileNameWithoutExtension(path);
            string outPath = Path.Combine(chunksPath, $"{baseName}_{++counter}.txt");

            File.WriteAllLines(outPath, lines);
            Console.WriteLine($"[Chunk] Terminado: {outPath}");
        }
    }

    /// <summary>
    /// Captura y cuenta las palabras de un archivo. Crea un JSON que los almacena
    /// </summary>
    /// <param name="path"></param>
    private static void CountAndSerialize(string path)
    {
        Dictionary<string, int> count = [];
        foreach (string line in File.ReadLines(path))
        {
            foreach (Match match in wordRegex.Matches(line))
            {
                string word = NormalizeWord(match.Value);
                count[word] = count.GetValueOrDefault(word) + 1;
            }
        }

        string json = JsonSerializer.Serialize(count, jsonContext.DictionaryStringInt32);
        string outPath = Path.Combine(resultsPath, $"{Path.GetFileNameWithoutExtension(path)}.json");
        File.WriteAllText(outPath, json);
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
