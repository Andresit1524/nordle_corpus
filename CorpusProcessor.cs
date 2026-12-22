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
        await FuseCounts();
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
    private static async Task FuseCounts()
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

        string finalJson = JsonSerializer.Serialize(
                new Dictionary<string, int>(finalDict),
                jsonContext.DictionaryStringInt32
            );
        File.WriteAllText("count.json", finalJson);
        Console.WriteLine("[Fusionado] Terminada la fusión de JSON");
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
                string word = match.Value;
                count[word] = count.GetValueOrDefault(word) + 1;
            }
        }

        string json = JsonSerializer.Serialize(count, jsonContext.DictionaryStringInt32);
        string outPath = Path.Combine(resultsPath, $"{Path.GetFileNameWithoutExtension(path)}.json");
        File.WriteAllText(outPath, json);
    }
}
