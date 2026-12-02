using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using CSMath;
using DLM.desenho;
using DLM.TecnoMetalDecoder;
using HelixToolkit.Wpf;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace DLM.helix
{
    using Color = System.Windows.Media.Color;
    using Quaternion = System.Windows.Media.Media3D.Quaternion;
    public class TextoDwgDireto
    {
        public string Texto;
        public Point3D Posicao;
        public Color Cor;
        public double Altura;
        public double RotacaoGraus;
    }

    /// <summary>
    /// Resultado congelado (thread-safe) da leitura direta de arquivos DWG via ACadSharp
    /// no HelixViewport3D (sem conversão DWG -> DXF).
    /// </summary>
    public class ResultadoDwgDireto
    {
        public bool Eh3D { get; set; }
        public bool ModoLeve { get; set; }
        public int TotalEntidades { get; set; }
        public int TotalTriangulos { get; set; }
        public int TotalSegmentos { get; set; }
        public Model3DGroup MalhasSolidas { get; set; }
        public List<Tuple<Color, Point3DCollection>> GruposLinhas { get; set; } = new List<Tuple<Color, Point3DCollection>>();
        public List<TextoDwgDireto> Textos { get; set; } = new List<TextoDwgDireto>();
        public CadDocument Documento { get; set; }
        public List<string> Layouts { get; set; } = new List<string>();
        public string LayoutAtivo { get; set; } = "Model";
        public VistaCad3D VistaAtiva { get; set; }
        public List<Vista2DTecnoMetal> VistasTecnoMetal2D { get; set; }
    }

    /// <summary>
    /// Leitor e renderizador direto de arquivos DWG usando ACadSharp (2D e 3D).
    /// Elimina a conversão DWG -> DXF -> netDxf, faz batching por cor em malhas congeladas
    /// e suporta textos, cotas, blocos, hachuras e abas de Layout/PaperSpace diretamente do DWG.
    /// </summary>
    public static class RenderACadSharp
    {
        private const int LIMITE_TRIS_MODO_LEVE = 250000;
        private const int LIMITE_SEGMENTOS_LINHAS_3D = 120000;
        private const int LIMITE_SEGMENTOS_LINHAS_MAX = 450000;
        private const int LIMITE_TEXTOS = 3500;
        private const int PASSOS_CIRCULO = 24;
        private const int PASSOS_ELIPSE = 28;
        private const int PASSOS_SPLINE = 16;

        private static readonly Regex RxMTextForm = new Regex(@"\\[A-Za-z][^;]*;|[{}]", RegexOptions.Compiled);

        private class GrupoMalha
        {
            public readonly Color Cor;
            public readonly Point3DCollection Posicoes = new Point3DCollection(1024);
            public readonly Int32Collection Indices = new Int32Collection(1536);

            public GrupoMalha(Color cor) { Cor = cor; }
        }

        private class ContextoLeitura
        {
            public readonly Dictionary<int, GrupoMalha> Malhas = new Dictionary<int, GrupoMalha>();
            public readonly Dictionary<int, List<Point3D>> Linhas = new Dictionary<int, List<Point3D>>();
            public readonly List<TextoDwgDireto> Textos = new List<TextoDwgDireto>();
            public double MinX = double.MaxValue, MinY = double.MaxValue, MinZ = double.MaxValue;
            public double MaxX = double.MinValue, MaxY = double.MinValue, MaxZ = double.MinValue;
            public int TotalEntidades;
            public int TotalFaces3D;
            public int TotalDimensoes2D;
            public int TotalSegmentos3D;
            public int TotalTriangulos;
            public int TotalSegmentos;
            public bool LimiteLinhasAtingido;
            public bool FundoEscuro = true;
            public Rect? RecorteClip2D;
        }

        public static ResultadoDwgDireto CarregarDwgDireto(
            string caminho,
            Action<int, int, string> progresso = null,
            CancellationToken cancel = default(CancellationToken))
        {
            if (string.IsNullOrWhiteSpace(caminho) || !File.Exists(caminho)) return null;

            cancel.ThrowIfCancellationRequested();
            progresso?.Invoke(10, 100, "Lendo DWG diretamente (ACadSharp)...");

            CadDocument doc;
            bool ehDxf = caminho.EndsWith(".dxf", StringComparison.OrdinalIgnoreCase);
            using (var fs = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (ehDxf)
                {
                    using (var reader = new DxfReader(fs))
                        doc = reader.Read();
                }
                else
                {
                    using (var reader = new DwgReader(fs))
                        doc = reader.Read();
                }
            }

            cancel.ThrowIfCancellationRequested();
            if (doc == null) return null;

            bool modelTem3D = ModelContemEntidades3D(doc);
            string layoutInicial = "Model";
            var layouts = ObterNomesLayouts(doc);
            if (!modelTem3D)
            {
                foreach (var ln in layouts)
                {
                    if (string.Equals(ln, "Model", StringComparison.OrdinalIgnoreCase)) continue;
                    var layObj = doc.Layouts?.FirstOrDefault(l => l != null && string.Equals(l.Name, ln, StringComparison.OrdinalIgnoreCase));
                    if (LayoutTemConteudoDesenho(layObj))
                    {
                        layoutInicial = ln;
                        break;
                    }
                }
            }
            List<Vista2DTecnoMetal> vistasTecno2D = null;
            try
            {
                var clsTec2D = doc.Classes?.GetByName("TEC_CONV3D2D");
                if (clsTec2D != null && clsTec2D.InstanceCount > 0)
                {
                    progresso?.Invoke(32, 100, "Decodificando vistas 2D TecnoMetal...");
                    vistasTecno2D = TecnoMetalVista2DLeitor.LerVistas2D(caminho, cancel);
                }
            }
            catch { }

            return CarregarLayoutDwgDireto(doc, layoutInicial, progresso, cancel, vistasTecno2D);
        }

        public static ResultadoDwgDireto CarregarLayoutDwgDireto(
            CadDocument doc,
            string nomeLayout,
            Action<int, int, string> progresso = null,
            CancellationToken cancel = default(CancellationToken), List<Vista2DTecnoMetal> vistasTecno2D = null)
        {
            if (doc == null) return null;

            var nomesLayouts = ObterNomesLayouts(doc);
            string layoutAlvo = string.IsNullOrWhiteSpace(nomeLayout) ? "Model" : nomeLayout;
            bool ehModel = string.Equals(layoutAlvo, "Model", StringComparison.OrdinalIgnoreCase);

            progresso?.Invoke(45, 100, ehModel ? "Processando geometria DWG..." : $"Processando layout {layoutAlvo}...");

            var ctx = new ContextoLeitura { FundoEscuro = true };
            var ident = Matrix3D.Identity;

            if (ehModel)
            {
                var entidades = doc.ModelSpace?.Entities;
                if (entidades != null)
                {
                    int totalRaiz = entidades.Count;
                    int idx = 0;
                    foreach (var ent in entidades)
                    {
                        if ((idx & 2047) == 0)
                        {
                            cancel.ThrowIfCancellationRequested();
                            if (totalRaiz > 0 && progresso != null)
                            {
                                int pct = 45 + (int)((idx * 35L) / totalRaiz);
                                progresso(pct, 100, "Processando geometria (" + idx.ToString("N0") + "/" + totalRaiz.ToString("N0") + ")...");
                            }
                        }
                        idx++;
                        ProcessarEntidade(ent, ident, null, ctx, 0, cancel);
                    }
                    ProcessarVistasTecno2D(vistasTecno2D, ident, ctx, cancel);
                }
            }
            else
            {
                var layout = doc.Layouts?.FirstOrDefault(l => l != null && string.Equals(l.Name, layoutAlvo, StringComparison.OrdinalIgnoreCase));
                var blocoPaper = layout?.AssociatedBlock;
                if (blocoPaper != null && blocoPaper.Entities != null)
                {
                    foreach (var ent in blocoPaper.Entities)
                    {
                        cancel.ThrowIfCancellationRequested();
                        if (ent is ACadSharp.Entities.Viewport vpEnt)
                        {
                            ProcessarViewportPaperSpace(doc, vpEnt, ctx, cancel, vistasTecno2D);
                        }
                        else
                        {
                            ProcessarEntidade(ent, ident, null, ctx, 0, cancel);
                        }
                    }
                }
            }

            cancel.ThrowIfCancellationRequested();

            double spanZ = (ctx.MaxZ > ctx.MinZ) ? (ctx.MaxZ - ctx.MinZ) : 0.0;
            double spanXY = Math.Max(
                ctx.MaxX > ctx.MinX ? (ctx.MaxX - ctx.MinX) : 0.0,
                ctx.MaxY > ctx.MinY ? (ctx.MaxY - ctx.MinY) : 0.0);
            // 3DFACE / malhas 3D no Model sao SEMPRE 3D (independente de existir aba Layout1 no DWG).
            // Aba Layout (PaperSpace) e SEMPRE 2D Top travado (ehModel == false => eh3D == false).
            bool temMalha3DReal = ctx.TotalFaces3D > 0;
            bool temWireframe3DReal = ctx.TotalDimensoes2D == 0
                && spanZ > 1.0
                && spanXY > 0.0
                && ctx.TotalSegmentos3D >= 6
                && ctx.TotalSegmentos > 0
                && (ctx.TotalSegmentos3D / (double)ctx.TotalSegmentos) >= 0.15;
            bool eh3D = ehModel && (temMalha3DReal || temWireframe3DReal);
            bool modoLeve = ctx.TotalTriangulos > LIMITE_TRIS_MODO_LEVE || (eh3D && ctx.TotalSegmentos > LIMITE_SEGMENTOS_LINHAS_3D);

            if (eh3D)
            {
                int kBranco = ChaveCor(Color.FromRgb(255, 255, 255));
                if (ctx.Linhas.TryGetValue(kBranco, out var ptsBrancos))
                {
                    ctx.Linhas.Remove(kBranco);
                    int kEscuro = ChaveCor(Color.FromRgb(45, 55, 72));
                    if (!ctx.Linhas.TryGetValue(kEscuro, out var dst))
                    {
                        dst = new List<Point3D>(ptsBrancos.Count);
                        ctx.Linhas[kEscuro] = dst;
                    }
                    dst.AddRange(ptsBrancos);
                }
            }

            double cx = ctx.MinX < double.MaxValue ? (ctx.MinX + ctx.MaxX) * 0.5 : 0.0;
            double cy = ctx.MinY < double.MaxValue ? (ctx.MinY + ctx.MaxY) * 0.5 : 0.0;
            double cz = (eh3D && ctx.MinZ < double.MaxValue) ? ctx.MinZ : 0.0;
            bool centralizar = Math.Abs(cx) > 10000.0 || Math.Abs(cy) > 10000.0 || Math.Abs(cz) > 10000.0;
            double ox = centralizar ? cx : 0.0;
            double oy = centralizar ? cy : 0.0;
            double oz = centralizar ? cz : 0.0;

            progresso?.Invoke(82, 100, modoLeve ? "Otimizando geometria DWG (modo leve)..." : "Construindo visualização DWG...");

            var res = new ResultadoDwgDireto
            {
                Eh3D = eh3D,
                ModoLeve = modoLeve,
                TotalEntidades = ctx.TotalEntidades,
                TotalTriangulos = ctx.TotalTriangulos,
                TotalSegmentos = ctx.TotalSegmentos,
                Documento = doc,
                Layouts = nomesLayouts,
                LayoutAtivo = layoutAlvo,
                VistaAtiva = ehModel ? LerVistaAtiva(doc) : null,
                VistasTecnoMetal2D = vistasTecno2D
            };

            if (ctx.Malhas.Count > 0)
            {
                var group = new Model3DGroup();
                foreach (var grp in ctx.Malhas.Values)
                {
                    cancel.ThrowIfCancellationRequested();
                    if (grp.Indices.Count == 0) continue;

                    Point3DCollection pos = grp.Posicoes;
                    if (centralizar || !eh3D)
                    {
                        var desloc = new Point3DCollection(pos.Count);
                        for (int i = 0; i < pos.Count; i++)
                        {
                            var pt = pos[i];
                            desloc.Add(new Point3D(pt.X - ox, pt.Y - oy, eh3D ? (pt.Z - oz) : 0.0));
                        }
                        pos = desloc;
                    }

                    pos.Freeze();
                    grp.Indices.Freeze();

                    var mesh = new MeshGeometry3D
                    {
                        Positions = pos,
                        TriangleIndices = grp.Indices
                    };
                    mesh.Freeze();

                    var brush = new SolidColorBrush(grp.Cor);
                    brush.Freeze();
                    var mat = new DiffuseMaterial(brush);
                    mat.Freeze();

                    var gm = new GeometryModel3D(mesh, mat) { BackMaterial = mat };
                    gm.Freeze();
                    group.Children.Add(gm);
                }

                if (group.Children.Count > 0)
                {
                    group.Freeze();
                    res.MalhasSolidas = group;
                }
            }

            bool incluirLinhas = !(modoLeve && ctx.TotalTriangulos > 0 && ctx.TotalSegmentos > LIMITE_SEGMENTOS_LINHAS_3D);
            if (incluirLinhas && ctx.Linhas.Count > 0)
            {
                foreach (var kv in ctx.Linhas)
                {
                    cancel.ThrowIfCancellationRequested();
                    if (kv.Value.Count < 2) continue;

                    var pts = new Point3DCollection(kv.Value.Count);
                    for (int i = 0; i < kv.Value.Count; i++)
                    {
                        var pt = kv.Value[i];
                        pts.Add(new Point3D(pt.X - ox, pt.Y - oy, eh3D ? (pt.Z - oz) : 0.0));
                    }
                    pts.Freeze();
                    res.GruposLinhas.Add(Tuple.Create(CorDeChave(kv.Key), pts));
                }
            }

            if (ctx.Textos.Count > 0)
            {
                foreach (var t in ctx.Textos)
                {
                    if (centralizar)
                    {
                        t.Posicao = new Point3D(t.Posicao.X - ox, t.Posicao.Y - oy, t.Posicao.Z - oz);
                    }
                    if (eh3D && t.Cor == Color.FromRgb(255, 255, 255))
                    {
                        t.Cor = Color.FromRgb(45, 55, 72);
                    }
                    res.Textos.Add(t);
                }
            }

            progresso?.Invoke(100, 100, "DWG carregado.");
            return res;
        }

        private static bool ModelContemEntidades3D(CadDocument doc)
        {
            var ents = doc?.ModelSpace?.Entities;
            if (ents == null) return false;
            foreach (var ent in ents)
            {
                if (ent is Face3D || ent is PolyfaceMesh || ent is PolygonMesh || ent is Mesh)
                    return true;
            }
            return false;
        }

        private static bool LayoutTemConteudoDesenho(ACadSharp.Objects.Layout layObj)
        {
            var ents = layObj?.AssociatedBlock?.Entities;
            if (ents == null || ents.Count == 0) return false;
            foreach (var e in ents)
            {
                if (!(e is ACadSharp.Entities.Viewport))
                    return true;
            }
            return false;
        }

        public static VistaCad3D LerVistaAtiva(CadDocument doc)
        {
            if (doc?.VPorts == null) return null;
            ACadSharp.Tables.VPort vp = null;
            foreach (var v in doc.VPorts)
            {
                if (v == null) continue;
                if (string.Equals(v.Name, "*Active", StringComparison.OrdinalIgnoreCase))
                {
                    vp = v;
                    break;
                }
                if (vp == null) vp = v;
            }
            if (vp == null) return null;
            var d = vp.Direction;
            double len = Math.Sqrt(d.X * d.X + d.Y * d.Y + d.Z * d.Z);
            if (len < 1e-6) return null;
            return new VistaCad3D
            {
                Nome = vp.Name ?? "*Active",
                Direcao = new DLM.IFCEngine.IfcVetor(d.X / len, d.Y / len, d.Z / len),
                Alvo = new DLM.IFCEngine.IfcVetor(vp.Target.X, vp.Target.Y, vp.Target.Z)
            };
        }
        public static List<string> ObterNomesLayouts(CadDocument doc)
        {
            var lista = new List<string> { "Model" };
            if (doc?.Layouts == null) return lista;
            try
            {
                var papers = doc.Layouts
                    .Where(l => l != null && !string.IsNullOrWhiteSpace(l.Name) && !string.Equals(l.Name, "Model", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(l => l.TabOrder)
                    .Select(l => l.Name)
                    .Distinct(StringComparer.OrdinalIgnoreCase);
                lista.AddRange(papers);
            }
            catch { }
            return lista;
        }

        private static void ProcessarViewportPaperSpace(CadDocument doc, ACadSharp.Entities.Viewport vpEnt, ContextoLeitura ctx, CancellationToken cancel, List<Vista2DTecnoMetal> vistasTecno2D)
        {
            if (doc?.ModelSpace?.Entities == null || vpEnt == null) return;
            if (vpEnt.Id <= 1) return;
            if (vpEnt.Width <= 0.01 || vpEnt.Height <= 0.01 || vpEnt.ViewHeight <= 0.0001) return;

            double escala = vpEnt.Height / vpEnt.ViewHeight;
            double vcx = vpEnt.ViewCenter.X;
            double vcy = vpEnt.ViewCenter.Y;
            double pcx = vpEnt.Center.X;
            double pcy = vpEnt.Center.Y;

            var m = Matrix3D.Identity;
            m.Translate(new Vector3D(-vcx, -vcy, 0));
            m.Scale(new Vector3D(escala, escala, escala));
            if (Math.Abs(vpEnt.TwistAngle) > 1e-6)
            {
                m.Rotate(new Quaternion(new Vector3D(0, 0, 1), vpEnt.TwistAngle * 180.0 / Math.PI));
            }
            m.Translate(new Vector3D(pcx, pcy, 0));

            var clipAnterior = ctx.RecorteClip2D;
            ctx.RecorteClip2D = new Rect(pcx - vpEnt.Width * 0.5, pcy - vpEnt.Height * 0.5, vpEnt.Width, vpEnt.Height);
            try
            {
                foreach (var ent in doc.ModelSpace.Entities)
                {
                    cancel.ThrowIfCancellationRequested();
                    ProcessarEntidade(ent, m, null, ctx, 0, cancel);
                }
                ProcessarVistasTecno2D(vistasTecno2D, m, ctx, cancel);
            }
            finally
            {
                ctx.RecorteClip2D = clipAnterior;
            }
        }

                private static void ProcessarVistasTecno2D(List<Vista2DTecnoMetal> vistas, Matrix3D tf, ContextoLeitura ctx, CancellationToken cancel)
        {
            if (vistas == null || vistas.Count == 0) return;
            foreach (var v in vistas)
            {
                if (v == null) continue;
                cancel.ThrowIfCancellationRequested();
                foreach (var seg in v.Segmentos)
                {
                    if (ctx.LimiteLinhasAtingido) return;
                    var cor = Color.FromRgb(seg.R, seg.G, seg.B);
                    var a = tf.Transform(new Point3D(seg.X1, seg.Y1, 0));
                    var b = tf.Transform(new Point3D(seg.X2, seg.Y2, 0));
                    AdicionarLinha(ctx, cor, a, b);
                }
                foreach (var cir in v.Circulos)
                {
                    if (ctx.LimiteLinhasAtingido) return;
                    var cor = Color.FromRgb(cir.R, cir.G, cir.B);
                    AdicionarArco(ctx, cor, new XYZ(cir.Cx, cir.Cy, 0), cir.Raio, 0.0, Math.PI * 2.0, tf);
                }
            }
        }

        public static void AplicarNoViewport(HelixViewport3D vp, ResultadoDwgDireto res)
        {
            if (vp == null || res == null) return;

            if (res.MalhasSolidas != null)
            {
                vp.Children.Add(new ModelVisual3D { Content = res.MalhasSolidas });
            }

            foreach (var grp in res.GruposLinhas)
            {
                if (grp.Item2 == null || grp.Item2.Count < 2) continue;
                vp.Children.Add(new LinesVisual3D
                {
                    Color = grp.Item1,
                    Thickness = res.Eh3D ? 1.0 : 1.15,
                    Points = grp.Item2
                });
            }

            if (res.Textos != null && res.Textos.Count > 0)
            {
                foreach (var t in res.Textos)
                {
                    if (string.IsNullOrWhiteSpace(t.Texto)) continue;
                    var br = new SolidColorBrush(t.Cor);
                    br.Freeze();
                    double alt = Math.Max(0.5, t.Altura);
                    var tv = t.Texto.TextVisual3D(new P3d(t.Posicao.X, t.Posicao.Y, t.Posicao.Z), br, alt, HorizontalAlignment.Left, VerticalAlignment.Bottom, t.RotacaoGraus);
                    if (tv != null) vp.Children.Add(tv);
                }
            }
        }

        private static void ProcessarEntidade(
            Entity ent,
            Matrix3D tf,
            Color? corHerdada,
            ContextoLeitura ctx,
            int depth,
            CancellationToken cancel)
        {
            if (ent == null || ent.IsInvisible) return;
            if (ent.Layer != null && (!ent.Layer.IsOn || ent.Layer.Flags.HasFlag(ACadSharp.Tables.LayerFlags.Frozen))) return;

            ctx.TotalEntidades++;
            Color cor = ResolverCor(ent, corHerdada, ctx.FundoEscuro);

            if (ent is Face3D f3)
            {
                ctx.TotalFaces3D++;
                var p1 = Transformar(f3.FirstCorner, tf);
                var p2 = Transformar(f3.SecondCorner, tf);
                var p3 = Transformar(f3.ThirdCorner, tf);
                var p4 = Transformar(f3.FourthCorner, tf);
                AdicionarTriangulo(ctx, cor, p1, p2, p3);
                if (!PontosIguais(p3, p4) && !PontosIguais(p1, p4))
                {
                    AdicionarTriangulo(ctx, cor, p1, p3, p4);
                }
                return;
            }

            if (ent is Solid sol)
            {
                var p1 = Transformar(sol.FirstCorner, tf);
                var p2 = Transformar(sol.SecondCorner, tf);
                var p3 = Transformar(sol.ThirdCorner, tf);
                var p4 = Transformar(sol.FourthCorner, tf);
                AdicionarTriangulo(ctx, cor, p1, p2, p3);
                if (!PontosIguais(p3, p4) && !PontosIguais(p2, p4))
                {
                    AdicionarTriangulo(ctx, cor, p2, p4, p3);
                }
                return;
            }

            if (ent is Dimension dim && depth < 8 && dim.Block != null)
            {
                ctx.TotalDimensoes2D++;
                foreach (var sub in dim.Block.Entities)
                {
                    cancel.ThrowIfCancellationRequested();
                    ProcessarEntidade(sub, tf, cor, ctx, depth + 1, cancel);
                }
                return;
            }

            if (ent is Insert ins && depth < 8)
            {
                if (ins.Block != null)
                {
                    var mLocal = MatrizInsert(ins);
                    var mTotal = Matrix3D.Multiply(mLocal, tf);
                    foreach (var sub in ins.Block.Entities)
                    {
                        cancel.ThrowIfCancellationRequested();
                        ProcessarEntidade(sub, mTotal, cor, ctx, depth + 1, cancel);
                    }
                }
                if (ins.Attributes != null)
                {
                    foreach (var att in ins.Attributes)
                    {
                        ProcessarEntidade(att, tf, cor, ctx, depth + 1, cancel);
                    }
                }
                return;
            }

            if (ent is TextEntity txt)
            {
                AdicionarTexto(ctx, txt.Value, txt.InsertPoint, cor, txt.Height, txt.Rotation * 180.0 / Math.PI, tf);
                return;
            }

            if (ent is MText mtxt)
            {
                string limpo = LimparMText(mtxt.Value);
                AdicionarTexto(ctx, limpo, mtxt.InsertPoint, cor, mtxt.Height, mtxt.Rotation * 180.0 / Math.PI, tf);
                return;
            }

            if (ctx.LimiteLinhasAtingido) return;

            if (ent is Line ln)
            {
                AdicionarLinha(ctx, cor, Transformar(ln.StartPoint, tf), Transformar(ln.EndPoint, tf));
            }
            else if (ent is LwPolyline lwp)
            {
                var verts = lwp.Vertices;
                int n = verts.Count;
                if (n < 2) return;
                int count = lwp.IsClosed ? n : n - 1;
                double z = lwp.Elevation;
                for (int i = 0; i < count; i++)
                {
                    var va = verts[i];
                    var vb = verts[(i + 1) % n];
                    if (Math.Abs(va.Bulge) > 1e-4)
                    {
                        AdicionarArcoBulge(ctx, cor, va.Location.X, va.Location.Y, vb.Location.X, vb.Location.Y, z, va.Bulge, tf);
                    }
                    else
                    {
                        AdicionarLinha(ctx, cor, Transformar(new XYZ(va.Location.X, va.Location.Y, z), tf), Transformar(new XYZ(vb.Location.X, vb.Location.Y, z), tf));
                    }
                }
            }
            else if (ent is Polyline2D p2d)
            {
                var verts = new List<XYZ>();
                foreach (var v in p2d.Vertices) verts.Add(v.Location);
                AdicionarPolilinha(ctx, cor, verts, p2d.IsClosed, tf);
            }
            else if (ent is Polyline3D p3d)
            {
                var verts = new List<XYZ>();
                foreach (var v in p3d.Vertices) verts.Add(v.Location);
                AdicionarPolilinha(ctx, cor, verts, p3d.IsClosed, tf);
            }
            else if (ent is Leader ldr && ldr.Vertices != null && ldr.Vertices.Count >= 2)
            {
                AdicionarPolilinha(ctx, cor, ldr.Vertices, false, tf);
            }
            else if (ent is Arc arc)
            {
                AdicionarArco(ctx, cor, arc.Center, arc.Radius, arc.StartAngle, arc.EndAngle, tf);
            }
            else if (ent is Circle cir)
            {
                AdicionarArco(ctx, cor, cir.Center, cir.Radius, 0.0, Math.PI * 2.0, tf);
            }
            else if (ent is Ellipse ell)
            {
                double t0 = ell.StartParameter;
                double t1 = ell.EndParameter;
                if (t1 <= t0) t1 += Math.PI * 2.0;
                double dt = (t1 - t0) / PASSOS_ELIPSE;
                var maj = ell.MajorAxisEndPoint;
                double ratio = ell.RadiusRatio;
                var min = new XYZ(-maj.Y * ratio, maj.X * ratio, 0);
                Point3D? prev = null;
                for (int i = 0; i <= PASSOS_ELIPSE; i++)
                {
                    double t = t0 + dt * i;
                    double ct = Math.Cos(t);
                    double st = Math.Sin(t);
                    var p = new XYZ(
                        ell.Center.X + maj.X * ct + min.X * st,
                        ell.Center.Y + maj.Y * ct + min.Y * st,
                        ell.Center.Z + maj.Z * ct + min.Z * st);
                    var pt = Transformar(p, tf);
                    if (prev.HasValue) AdicionarLinha(ctx, cor, prev.Value, pt);
                    prev = pt;
                }
            }
            else if (ent is Spline sp && sp.ControlPoints.Count >= 2)
            {
                var pts = sp.FitPoints != null && sp.FitPoints.Count >= 2 ? sp.FitPoints : sp.ControlPoints;
                int passo = Math.Max(1, pts.Count / PASSOS_SPLINE);
                Point3D prev = Transformar(pts[0], tf);
                for (int i = passo; i < pts.Count; i += passo)
                {
                    var atual = Transformar(pts[i], tf);
                    AdicionarLinha(ctx, cor, prev, atual);
                    prev = atual;
                }
                if ((pts.Count - 1) % passo != 0)
                {
                    AdicionarLinha(ctx, cor, prev, Transformar(pts[pts.Count - 1], tf));
                }
            }
            else if (ent is Hatch hatch && hatch.Paths != null)
            {
                foreach (var path in hatch.Paths)
                {
                    if (path?.Edges == null) continue;
                    foreach (var edge in path.Edges)
                    {
                        if (edge is Hatch.BoundaryPath.Line hln)
                        {
                            AdicionarLinha(ctx, cor, Transformar(new XYZ(hln.Start.X, hln.Start.Y, hatch.Elevation), tf), Transformar(new XYZ(hln.End.X, hln.End.Y, hatch.Elevation), tf));
                        }
                        else if (edge is Hatch.BoundaryPath.Arc harc)
                        {
                            AdicionarArco(ctx, cor, new XYZ(harc.Center.X, harc.Center.Y, hatch.Elevation), harc.Radius, harc.StartAngle, harc.EndAngle, tf);
                        }
                        else if (edge is Hatch.BoundaryPath.Polyline hpl && hpl.Vertices != null && hpl.Vertices.Count >= 2)
                        {
                            var verts = hpl.Vertices.Select(v => new XYZ(v.X, v.Y, hatch.Elevation)).ToList();
                            AdicionarPolilinha(ctx, cor, verts, hpl.IsClosed, tf);
                        }
                    }
                }
            }
        }

        private static string LimparMText(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string r = s.Replace("\\P", "\n").Replace("\\~", " ").Replace("%%c", "Ø").Replace("%%C", "Ø").Replace("%%d", "°").Replace("%%D", "°").Replace("%%p", "±");
            r = RxMTextForm.Replace(r, "");
            return r.Trim();
        }

        private static void AdicionarTexto(ContextoLeitura ctx, string texto, XYZ pos, Color cor, double altura, double rotGraus, Matrix3D tf)
        {
            if (string.IsNullOrWhiteSpace(texto) || ctx.Textos.Count >= LIMITE_TEXTOS) return;
            var pt = Transformar(pos, tf);
            if (ctx.RecorteClip2D.HasValue && !ctx.RecorteClip2D.Value.Contains(pt.X, pt.Y)) return;
            double escala = Math.Sqrt(tf.M11 * tf.M11 + tf.M12 * tf.M12);
            if (escala <= 1e-6) escala = 1.0;
            double alt = Math.Max(0.5, (altura > 0 ? altura : 2.5) * escala);
            ctx.Textos.Add(new TextoDwgDireto
            {
                Texto = texto.Trim(),
                Posicao = pt,
                Cor = cor,
                Altura = alt,
                RotacaoGraus = rotGraus
            });
            ExpandirBounds(ctx, pt);
        }

        private static void AdicionarArcoBulge(ContextoLeitura ctx, Color cor, double x1, double y1, double x2, double y2, double z, double bulge, Matrix3D tf)
        {
            double dx = x2 - x1;
            double dy = y2 - y1;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist < 1e-6) return;
            double theta = 4.0 * Math.Atan(bulge);
            double sinHalf = Math.Sin(theta * 0.5);
            if (Math.Abs(sinHalf) < 1e-6)
            {
                AdicionarLinha(ctx, cor, Transformar(new XYZ(x1, y1, z), tf), Transformar(new XYZ(x2, y2, z), tf));
                return;
            }
            double r = Math.Abs(dist / (2.0 * sinHalf));
            double h = (dist * 0.5) / Math.Tan(theta * 0.5);
            double mx = (x1 + x2) * 0.5;
            double my = (y1 + y2) * 0.5;
            double nx = -dy / dist;
            double ny = dx / dist;
            double cx = mx + nx * h;
            double cy = my + ny * h;
            double a0 = Math.Atan2(y1 - cy, x1 - cx);
            int passos = Math.Max(4, (int)Math.Ceiling(Math.Abs(theta) / (Math.PI * 2.0) * PASSOS_CIRCULO));
            double da = theta / passos;
            Point3D prev = Transformar(new XYZ(x1, y1, z), tf);
            for (int i = 1; i <= passos; i++)
            {
                double a = a0 + da * i;
                var pt = Transformar(new XYZ(cx + r * Math.Cos(a), cy + r * Math.Sin(a), z), tf);
                AdicionarLinha(ctx, cor, prev, pt);
                prev = pt;
            }
        }

        private static void AdicionarPolilinha(ContextoLeitura ctx, Color cor, List<XYZ> verts, bool fechada, Matrix3D tf)
        {
            int n = verts.Count;
            if (n < 2) return;
            int count = fechada ? n : n - 1;
            for (int i = 0; i < count; i++)
            {
                AdicionarLinha(ctx, cor, Transformar(verts[i], tf), Transformar(verts[(i + 1) % n], tf));
            }
        }

        private static void AdicionarArco(ContextoLeitura ctx, Color cor, XYZ centro, double raio, double angIni, double angFim, Matrix3D tf)
        {
            if (raio <= 1e-6) return;
            double sweep = angFim - angIni;
            while (sweep <= 0) sweep += Math.PI * 2.0;
            int passos = Math.Max(6, (int)Math.Ceiling(sweep / (Math.PI * 2.0) * PASSOS_CIRCULO));
            double da = sweep / passos;
            Point3D? prev = null;
            for (int i = 0; i <= passos; i++)
            {
                double a = angIni + da * i;
                var pt = Transformar(new XYZ(centro.X + raio * Math.Cos(a), centro.Y + raio * Math.Sin(a), centro.Z), tf);
                if (prev.HasValue) AdicionarLinha(ctx, cor, prev.Value, pt);
                prev = pt;
            }
        }

        private static void AdicionarTriangulo(ContextoLeitura ctx, Color cor, Point3D p1, Point3D p2, Point3D p3)
        {
            if (ctx.RecorteClip2D.HasValue)
            {
                var r = ctx.RecorteClip2D.Value;
                if (!r.Contains(p1.X, p1.Y) && !r.Contains(p2.X, p2.Y) && !r.Contains(p3.X, p3.Y)) return;
            }
            int k = ChaveCor(cor);
            if (!ctx.Malhas.TryGetValue(k, out var grp))
            {
                grp = new GrupoMalha(cor);
                ctx.Malhas[k] = grp;
            }
            int b = grp.Posicoes.Count;
            grp.Posicoes.Add(p1);
            grp.Posicoes.Add(p2);
            grp.Posicoes.Add(p3);
            grp.Indices.Add(b);
            grp.Indices.Add(b + 1);
            grp.Indices.Add(b + 2);
            ctx.TotalTriangulos++;
            ExpandirBounds(ctx, p1);
            ExpandirBounds(ctx, p2);
            ExpandirBounds(ctx, p3);
        }

        private static void AdicionarLinha(ContextoLeitura ctx, Color cor, Point3D a, Point3D b)
        {
            if (ctx.LimiteLinhasAtingido) return;
            if (PontosIguais(a, b)) return;
            if (ctx.RecorteClip2D.HasValue)
            {
                var r = ctx.RecorteClip2D.Value;
                if (!r.Contains(a.X, a.Y) && !r.Contains(b.X, b.Y)) return;
            }
            int k = ChaveCor(cor);
            if (!ctx.Linhas.TryGetValue(k, out var pts))
            {
                pts = new List<Point3D>(256);
                ctx.Linhas[k] = pts;
            }
            pts.Add(a);
            pts.Add(b);
            ctx.TotalSegmentos++;
            if (Math.Abs(a.Z - b.Z) > 1.0) ctx.TotalSegmentos3D++;
            if (ctx.TotalSegmentos >= LIMITE_SEGMENTOS_LINHAS_MAX)
                ctx.LimiteLinhasAtingido = true;
            ExpandirBounds(ctx, a);
            ExpandirBounds(ctx, b);
        }

        private static void ExpandirBounds(ContextoLeitura ctx, Point3D p)
        {
            if (double.IsNaN(p.X) || double.IsNaN(p.Y) || double.IsNaN(p.Z)) return;
            if (p.X < ctx.MinX) ctx.MinX = p.X; if (p.X > ctx.MaxX) ctx.MaxX = p.X;
            if (p.Y < ctx.MinY) ctx.MinY = p.Y; if (p.Y > ctx.MaxY) ctx.MaxY = p.Y;
            if (p.Z < ctx.MinZ) ctx.MinZ = p.Z; if (p.Z > ctx.MaxZ) ctx.MaxZ = p.Z;
        }

        private static Point3D Transformar(XYZ p, Matrix3D tf)
        {
            return tf.Transform(new Point3D(p.X, p.Y, p.Z));
        }

        private static bool PontosIguais(Point3D a, Point3D b)
        {
            return Math.Abs(a.X - b.X) < 1e-6 && Math.Abs(a.Y - b.Y) < 1e-6 && Math.Abs(a.Z - b.Z) < 1e-6;
        }

        private static Matrix3D MatrizInsert(Insert ins)
        {
            var m = Matrix3D.Identity;
            if (ins.Block != null)
            {
                var orig = (ins.Block.BlockEntity != null ? ins.Block.BlockEntity.BasePoint : XYZ.Zero);
                if (Math.Abs(orig.X) > 1e-6 || Math.Abs(orig.Y) > 1e-6 || Math.Abs(orig.Z) > 1e-6)
                    m.Translate(new Vector3D(-orig.X, -orig.Y, -orig.Z));
            }
            double sx = Math.Abs(ins.XScale) < 1e-6 ? 1.0 : ins.XScale;
            double sy = Math.Abs(ins.YScale) < 1e-6 ? 1.0 : ins.YScale;
            double sz = Math.Abs(ins.ZScale) < 1e-6 ? 1.0 : ins.ZScale;
            m.Scale(new Vector3D(sx, sy, sz));
            if (Math.Abs(ins.Rotation) > 1e-6)
                m.Rotate(new Quaternion(new Vector3D(0, 0, 1), ins.Rotation * 180.0 / Math.PI));
            m.Translate(new Vector3D(ins.InsertPoint.X, ins.InsertPoint.Y, ins.InsertPoint.Z));
            return m;
        }

        private static Color ResolverCor(Entity ent, Color? corHerdada, bool fundoEscuro)
        {
            var ac = ent.Color;
            if (ac.IsByLayer && ent.Layer != null) ac = ent.Layer.Color;
            if (ac.IsByBlock && corHerdada.HasValue) return corHerdada.Value;

            if (ac.IsTrueColor) return Color.FromRgb(ac.R, ac.G, ac.B);

            switch (ac.Index)
            {
                case 1: return fundoEscuro ? Color.FromRgb(255, 68, 68) : Color.FromRgb(220, 38, 38);
                case 2: return fundoEscuro ? Color.FromRgb(255, 235, 59) : Color.FromRgb(202, 138, 4);
                case 3: return fundoEscuro ? Color.FromRgb(74, 222, 128) : Color.FromRgb(22, 163, 74);
                case 4: return fundoEscuro ? Color.FromRgb(34, 211, 238) : Color.FromRgb(8, 145, 178);
                case 5: return fundoEscuro ? Color.FromRgb(96, 165, 250) : Color.FromRgb(37, 99, 235);
                case 6: return fundoEscuro ? Color.FromRgb(232, 121, 249) : Color.FromRgb(192, 38, 211);
                case 7: return fundoEscuro ? Color.FromRgb(255, 255, 255) : Color.FromRgb(45, 55, 72);
                case 8: return Color.FromRgb(148, 163, 184);
                case 9: return Color.FromRgb(203, 213, 225);
                default:
                    if (ac.R != 0 || ac.G != 0 || ac.B != 0)
                        return Color.FromRgb(ac.R, ac.G, ac.B);
                    return fundoEscuro ? Color.FromRgb(255, 255, 255) : Color.FromRgb(71, 85, 105);
            }
        }

        private static int ChaveCor(Color c) => (c.R << 16) | (c.G << 8) | c.B;
        private static Color CorDeChave(int k) => Color.FromRgb((byte)((k >> 16) & 0xFF), (byte)((k >> 8) & 0xFF), (byte)(k & 0xFF));
    }
}
