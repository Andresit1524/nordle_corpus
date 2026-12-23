use std::collections::HashMap;
use std::fs::{self, File};
use std::io::{BufWriter, Read, Seek, SeekFrom, Write};
use std::path::Path;
use std::thread;
use std::time::Instant;

const WORD_LETTERS: usize = 5;
const MIN_FREQ: usize = 200;
const ELIGIBLE_WORDS: usize = 6000;
const CORPUS_PATH: &str = "corpus";

fn main() {
    let start = Instant::now();
    let num_threads = thread::available_parallelism()
        .map(|n| n.get())
        .unwrap_or(4);

    let entries = match fs::read_dir(CORPUS_PATH) {
        Ok(e) => e,
        Err(err) => {
            eprintln!("Error abriendo '{CORPUS_PATH}': {err}");
            std::process::exit(1);
        }
    };

    let mut total: HashMap<String, usize> = HashMap::new();

    for entry in entries.flatten() {
        let path = entry.path();
        if path.extension().and_then(|e| e.to_str()) != Some("txt") {
            continue;
        }
        println!("[Procesando] {}", path.display());
        process_file(&path, num_threads, &mut total);
        println!("[Terminado] {}", path.display());
    }

    export(&total);
    println!(
        "[Listo] {} palabras únicas en {:.2}s",
        total.len(),
        start.elapsed().as_secs_f64()
    );
}

/// Divide un archivo en rangos de bytes alineados a saltos de línea y los procesa en paralelo.
fn process_file(path: &Path, num_threads: usize, total: &mut HashMap<String, usize>) {
    let file_len = match fs::metadata(path) {
        Ok(m) => m.len(),
        Err(err) => {
            eprintln!("Error leyendo metadatos de '{}': {err}", path.display());
            return;
        }
    };

    if file_len == 0 {
        return;
    }

    let chunk_size = (file_len / num_threads as u64).max(1);
    let mut ranges = Vec::with_capacity(num_threads);
    let mut start = 0u64;

    if let Ok(mut f) = File::open(path) {
        while start < file_len {
            let mut end = (start + chunk_size).min(file_len);
            if end < file_len {
                // Avanza hasta el siguiente '\n' para no cortar palabras entre hilos.
                if f.seek(SeekFrom::Start(end)).is_ok() {
                    let mut buf = [0u8; 256];
                    loop {
                        match f.read(&mut buf) {
                            Ok(0) => {
                                end = file_len;
                                break;
                            }
                            Ok(n) => {
                                if let Some(pos) = buf[..n].iter().position(|&b| b == b'\n') {
                                    end += pos as u64 + 1;
                                    break;
                                }
                                end += n as u64;
                            }
                            Err(_) => {
                                end = file_len;
                                break;
                            }
                        }
                    }
                }
            }
            ranges.push((start, end));
            start = end;
        }
    }

    let local_maps: Vec<HashMap<String, usize>> = thread::scope(|s| {
        let handles: Vec<_> = ranges
            .into_iter()
            .map(|(r_start, r_end)| s.spawn(move || count_range(path, r_start, r_end)))
            .collect();

        handles.into_iter().map(|h| h.join().unwrap()).collect()
    });

    for map in local_maps {
        for (word, count) in map {
            *total.entry(word).or_insert(0) += count;
        }
    }
}

fn count_range(path: &Path, start: u64, end: u64) -> HashMap<String, usize> {
    let mut counts: HashMap<String, usize> = HashMap::new();
    let len = (end - start) as usize;
    let mut f = match File::open(path) {
        Ok(f) => f,
        Err(_) => return counts,
    };
    if f.seek(SeekFrom::Start(start)).is_err() {
        return counts;
    }

    // Lectura en bloques de 4 MB para mantener bajo el uso de RAM incluso en archivos de 7.5 GB.
    const BUF_SIZE: usize = 4 * 1024 * 1024;
    let mut reader = f.take(len as u64);
    let mut buf = vec![0u8; BUF_SIZE];
    let mut word = String::with_capacity(WORD_LETTERS * 2);
    let mut char_count = 0usize;
    let mut valid_word = true;
    let mut leftover = Vec::<u8>::new();

    loop {
        let n = match reader.read(&mut buf) {
            Ok(0) => break,
            Ok(n) => n,
            Err(_) => break,
        };

        let slice = if leftover.is_empty() {
            &buf[..n]
        } else {
            leftover.extend_from_slice(&buf[..n]);
            &leftover[..]
        };

        // Procesa solo UTF-8 completo; guarda cualquier secuencia multibyte partida al final.
        let (valid_str, remaining) = match std::str::from_utf8(slice) {
            Ok(s) => (s, &[][..]),
            Err(e) => {
                let valid_up_to = e.valid_up_to();
                let s = std::str::from_utf8(&slice[..valid_up_to]).unwrap();
                let rem = if e.error_len().is_none() {
                    &slice[valid_up_to..]
                } else {
                    // Byte inválido suelto: lo saltamos cerrando la palabra actual.
                    flush_word(&mut word, &mut char_count, &mut valid_word, &mut counts);
                    &slice[valid_up_to + e.error_len().unwrap()..]
                };
                (s, rem)
            }
        };

        for ch in valid_str.chars() {
            if let Some(norm) = normalize_spanish_letter(ch) {
                if valid_word {
                    if char_count < WORD_LETTERS {
                        word.push(norm);
                        char_count += 1;
                    } else {
                        // La palabra ya es más larga que WORD_LETTERS.
                        valid_word = false;
                    }
                }
            } else {
                flush_word(&mut word, &mut char_count, &mut valid_word, &mut counts);
            }
        }

        let rem_vec = remaining.to_vec();
        leftover = rem_vec;
    }

    flush_word(&mut word, &mut char_count, &mut valid_word, &mut counts);
    counts
}

#[inline]
fn flush_word(
    word: &mut String,
    char_count: &mut usize,
    valid_word: &mut bool,
    counts: &mut HashMap<String, usize>,
) {
    if *valid_word && *char_count == WORD_LETTERS {
        *counts.entry(word.clone()).or_insert(0) += 1;
    }
    word.clear();
    *char_count = 0;
    *valid_word = true;
}

/// Si `ch` es una letra del alfabeto español, devuelve su versión normalizada en minúscula
/// (quitando tildes y diéresis, conservando 'ñ'). En otro caso devuelve `None`.
#[inline]
fn normalize_spanish_letter(ch: char) -> Option<char> {
    match ch {
        'a'..='z' => Some(ch),
        'A'..='Z' => Some((ch as u8 + 32) as char),
        'á' | 'Á' => Some('a'),
        'é' | 'É' => Some('e'),
        'í' | 'Í' => Some('i'),
        'ó' | 'Ó' => Some('o'),
        'ú' | 'Ú' | 'ü' | 'Ü' => Some('u'),
        'ñ' | 'Ñ' => Some('ñ'),
        _ => None,
    }
}

fn export(total: &HashMap<String, usize>) {
    let mut entries: Vec<(&String, &usize)> = total
        .iter()
        .filter(|&(_, &count)| count >= MIN_FREQ)
        .collect();
    // count.json y words.txt en orden alfabético
    entries.sort_by(|a, b| a.0.cmp(b.0));

    // count.json
    let json_file = File::create("count.json").expect("No se pudo crear count.json");
    let mut json_w = BufWriter::new(json_file);
    writeln!(json_w, "{{").unwrap();
    for (i, (word, count)) in entries.iter().enumerate() {
        let comma = if i + 1 < entries.len() { "," } else { "" };
        writeln!(json_w, "  \"{word}\": {count}{comma}").unwrap();
    }
    writeln!(json_w, "}}").unwrap();
    println!("[Compilado] Terminada la compilación de resultados");

    // words.txt
    let words_file = File::create("words.txt").expect("No se pudo crear words.txt");
    let mut words_w = BufWriter::new(words_file);
    for (word, _) in &entries {
        writeln!(words_w, "{word}").unwrap();
    }

    // eligible_words.txt: las ELIGIBLE_WORDS más frecuentes, ordenadas alfabéticamente
    entries.sort_by(|a, b| b.1.cmp(a.1).then_with(|| a.0.cmp(b.0)));
    let mut eligible: Vec<&str> = entries
        .iter()
        .take(ELIGIBLE_WORDS)
        .map(|(w, _)| w.as_str())
        .collect();
    eligible.sort_unstable();

    let elig_file =
        File::create("eligible_words.txt").expect("No se pudo crear eligible_words.txt");
    let mut elig_w = BufWriter::new(elig_file);
    for word in eligible {
        writeln!(elig_w, "{word}").unwrap();
    }
    println!("[Exportado] Generados words.txt y eligible_words.txt");
}
