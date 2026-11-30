using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace DLM.helix
{
    /// <summary>
    /// Copia arquivos para uma pasta temporaria em %LOCALAPPDATA%\DLM\PreviewCache
    /// usando FileShare.ReadWrite | FileShare.Delete, garantindo que os visualizadores
    /// NUNCA travem ("pendurem") o arquivo original em disco ou na rede.
    /// </summary>
    public static class CacheArquivoPreview
    {
        private static readonly string PastaCache = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DLM",
            "PreviewCache");

        private static bool _limpezaDisparada;

        public static string ObterPastaCache()
        {
            if (!Directory.Exists(PastaCache))
                Directory.CreateDirectory(PastaCache);
            return PastaCache;
        }

        /// <summary>
        /// Retorna o caminho de uma copia local em AppData do arquivo informado.
        /// Se ja estiver no cache ou nao existir, retorna o proprio caminho.
        /// </summary>
        public static string ObterCopiaTemporaria(string caminhoOriginal)
        {
            if (string.IsNullOrWhiteSpace(caminhoOriginal)) return caminhoOriginal;
            try
            {
                string full = Path.GetFullPath(caminhoOriginal);
                if (full.StartsWith(PastaCache, StringComparison.OrdinalIgnoreCase))
                    return full;

                if (!File.Exists(full)) return caminhoOriginal;

                DispararLimpezaAntigosAsync();

                var fi = new FileInfo(full);
                string ext = fi.Extension ?? "";
                string chave = full.ToLowerInvariant() + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks;
                string hash = CalcularHashCurto(chave);
                string nomeLimpo = SanitizarNome(Path.GetFileNameWithoutExtension(full));
                if (nomeLimpo.Length > 48) nomeLimpo = nomeLimpo.Substring(0, 48);

                string dir = ObterPastaCache();
                string destino = Path.Combine(dir, nomeLimpo + "_" + hash + ext);

                if (File.Exists(destino))
                {
                    try
                    {
                        var dfi = new FileInfo(destino);
                        if (dfi.Length == fi.Length)
                            return destino;
                    }
                    catch { }
                }

                string tmp = destino + "." + Guid.NewGuid().ToString("N").Substring(0, 6) + ".tmp";
                using (var src = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var dst = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    src.CopyTo(dst, 131072);
                }

                try
                {
                    if (File.Exists(destino)) File.Delete(destino);
                    File.Move(tmp, destino);
                    return destino;
                }
                catch
                {
                    // Se outro processo ja moveu para destino, usa o tmp ou destino existente
                    if (File.Exists(destino))
                    {
                        try { File.Delete(tmp); } catch { }
                        return destino;
                    }
                    return tmp;
                }
            }
            catch
            {
                return caminhoOriginal;
            }
        }

        /// <summary>
        /// Localiza o PDF correspondente a um arquivo DWG/DXF/CAM/IFC (mesma pasta ou subpasta PDF/PDFs)
        /// e informa se o PDF esta desatualizado (mais antigo que o arquivo original).
        /// </summary>
        public static bool TentarLocalizarPdfCorrespondente(string caminhoOriginal, out string caminhoPdf, out bool pdfMaisAntigo)
        {
            caminhoPdf = null;
            pdfMaisAntigo = false;
            if (string.IsNullOrWhiteSpace(caminhoOriginal)) return false;

            try
            {
                string ext = (Path.GetExtension(caminhoOriginal) ?? "").ToUpperInvariant();
                if (ext == ".PDF") return false;

                string dir = Path.GetDirectoryName(caminhoOriginal);
                string nome = Path.GetFileNameWithoutExtension(caminhoOriginal);
                if (string.IsNullOrWhiteSpace(dir) || string.IsNullOrWhiteSpace(nome)) return false;

                string[] candidatos =
                {
                    Path.Combine(dir, nome + ".pdf"),
                    Path.Combine(dir, "PDF", nome + ".pdf"),
                    Path.Combine(dir, "PDFs", nome + ".pdf"),
                    Path.Combine(Directory.GetParent(dir)?.FullName ?? dir, "PDF", nome + ".pdf"),
                    Path.Combine(Directory.GetParent(dir)?.FullName ?? dir, "PDFs", nome + ".pdf")
                };

                foreach (var c in candidatos)
                {
                    if (!string.IsNullOrWhiteSpace(c) && File.Exists(c))
                    {
                        caminhoPdf = c;
                        if (File.Exists(caminhoOriginal))
                        {
                            var dtOrig = File.GetLastWriteTimeUtc(caminhoOriginal);
                            var dtPdf = File.GetLastWriteTimeUtc(c);
                            pdfMaisAntigo = dtPdf.AddSeconds(2) < dtOrig;
                        }
                        return true;
                    }
                }
            }
            catch { }

            return false;
        }

        private static string CalcularHashCurto(string texto)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(texto));
                var sb = new StringBuilder(16);
                for (int i = 0; i < 8; i++)
                    sb.Append(bytes[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private static string SanitizarNome(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "arq";
            var invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                bool bad = false;
                for (int j = 0; j < invalid.Length; j++)
                    if (ch == invalid[j]) { bad = true; break; }
                sb.Append(bad ? '_' : ch);
            }
            return sb.ToString();
        }

        private static void DispararLimpezaAntigosAsync()
        {
            if (_limpezaDisparada) return;
            _limpezaDisparada = true;
            Task.Run(() =>
            {
                try
                {
                    if (!Directory.Exists(PastaCache)) return;
                    var limite = DateTime.UtcNow.AddHours(-24);
                    foreach (var f in Directory.GetFiles(PastaCache))
                    {
                        try
                        {
                            if (File.GetLastAccessTimeUtc(f) < limite && File.GetLastWriteTimeUtc(f) < limite)
                                File.Delete(f);
                        }
                        catch { }
                    }
                }
                catch { }
            });
        }
    }
}

