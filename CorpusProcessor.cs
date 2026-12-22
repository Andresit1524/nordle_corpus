public class CorpusProcessor
{
    // Cantidad de tareas en paralelo para el contador
    private const int SIM_TASKS = 16;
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
        Dictionary<Task, string> fileTasks = [];

        // Segmenta cada archivo usando tareas en paralelo
        // TODO: implementar el límite de SIM_TASKS
        foreach (string filePath in filePaths)
        {
            fileTasks.Add(Task.Run(() => Chunk(filePath)), filePath);
        }

        // Captura todas las tareas a medida que acaban y las imprime
        while (fileTasks.Count != 0)
        {
            Task finished = await Task.WhenAny(fileTasks.Keys);
            Console.WriteLine($"[Archivo] Terminado: {fileTasks[finished]}");
            fileTasks.Remove(finished);
        }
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
            string outPath = $"{Path.GetFileNameWithoutExtension(path)}_{++counter}.txt";
            File.WriteAllLines(outPath, lines);
            Console.WriteLine($"[Chunk] Terminado: {outPath}");
        }
    }
}
