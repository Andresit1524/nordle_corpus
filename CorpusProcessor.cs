public class CorpusProcessor
{
    // Cantidad de líneas por fragmento (chunk)
    private const int chunkLines = 1000;

    // Ruta del corpus
    private const string corpusPath = @"corpus";
    // Ruta de los chunks
    private const string chunkPath = @"chunks";


    public static async Task Main()
    {
        await Preprocess();
    }

    public async static Task Preprocess()
    {
        var filePaths = Directory.EnumerateFiles(corpusPath, "*.txt");
        var options = new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount };

        Directory.CreateDirectory(chunkPath);

        await Parallel.ForEachAsync(filePaths, options, (file, _) =>
        {
            Chunk(file);
            Console.WriteLine($"[Archivo] Terminado: {file}");
            return ValueTask.CompletedTask;
        });
    }

    /// <summary>
    /// Parte un archivo de texto por fragmentos del tamaño dado en archivos
    /// </summary>
    /// <param name="path">Ruta del archivo a procesar</param>
    private static void Chunk(string path)
    {
        int counter = 0;
        foreach (string[] lines in File.ReadLines(path).Chunk(chunkLines))
        {
            string baseName = Path.GetFileNameWithoutExtension(path);
            string outPath = Path.Combine(chunkPath, $"{baseName}_{++counter}.txt");

            File.WriteAllLines(outPath, lines);
            Console.WriteLine($"[Chunk] Terminado: {outPath}");
        }
    }
}
