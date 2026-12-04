using Conexoes;
using DLM.cam;
using DLM.vars;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DLM.helix
{
    /// <summary>
    /// Desenhador técnico 2D padrão CAD para ReadCAM:
    /// - LIV2 (Mesa Superior) em cima (somente se tiver geometria)
    /// - LIV1 (Alma / Chapa) no centro
    /// - LIV3 (Mesa Inferior) embaixo (somente se tiver geometria)
    /// - Corte / Seção Transversal sempre à direita (+ detalhes de solda quando existirem)
    /// - UCSIcon na origem (0,0) de cada vista
    /// </summary>
    public static class CAMDesenho2DCanvas
    {
        private static readonly Brush BrFundo = Freeze(new SolidColorBrush(Color.FromRgb(20, 25, 35)));
        private static readonly Brush BrPainelBg = Freeze(new SolidColorBrush(Color.FromRgb(26, 32, 44)));
        private static readonly Brush BrBorda = Freeze(new SolidColorBrush(Color.FromRgb(51, 65, 85)));
        private static readonly Brush BrPecaFill = Freeze(new SolidColorBrush(Color.FromRgb(22, 52, 38)));
        private static readonly Brush BrPecaStroke = Freeze(new SolidColorBrush(Color.FromRgb(34, 197, 94)));
        private static readonly Brush BrTextoClaro = Freeze(new SolidColorBrush(Color.FromRgb(241, 245, 249)));
        private static readonly Brush BrTextoSuave = Freeze(new SolidColorBrush(Color.FromRgb(148, 163, 184)));
        private static readonly Brush BrCotaLinha = Freeze(new SolidColorBrush(Color.FromRgb(148, 163, 184)));
        private static readonly Brush BrCotaTexto = Freeze(new SolidColorBrush(Color.FromRgb(226, 232, 240)));
        private static readonly Brush BrDobra = Freeze(new SolidColorBrush(Color.FromRgb(217, 70, 239)));
        private static readonly Brush BrFuro = Freeze(new SolidColorBrush(Color.FromRgb(239, 68, 68)));
        private static readonly Brush BrFuroFill = Freeze(new SolidColorBrush(Color.FromRgb(69, 26, 26)));
        private static readonly Brush BrRecorteInt = Freeze(new SolidColorBrush(Color.FromRgb(249, 115, 22)));
        private static readonly Brush BrSolda = Freeze(new SolidColorBrush(Color.FromRgb(250, 204, 21)));
        private static readonly Brush BrUcsX = Freeze(new SolidColorBrush(Color.FromRgb(239, 68, 68)));
        private static readonly Brush BrUcsY = Freeze(new SolidColorBrush(Color.FromRgb(34, 197, 94)));

        public class FuroHit2D
        {
            public FaceNum Face { get; set; }
            public int Indice { get; set; }
            public double Cx { get; set; }
            public double Cy { get; set; }
            public double RaioPx { get; set; }
        }

        public class ArestaHit2D
        {
            public int Indice { get; set; }
            public double X1 { get; set; }
            public double Y1 { get; set; }
            public double X2 { get; set; }
            public double Y2 { get; set; }
            public bool Arco { get; set; }
        }

        public class VerticeHit2D
        {
            public int Indice { get; set; }
            public double Cx { get; set; }
            public double Cy { get; set; }
        }

        public class FaceArea2D
        {
            public FaceNum Face { get; set; }
            public double Dx { get; set; }
            public double Dy { get; set; }
            public double Dw { get; set; }
            public double Dh { get; set; }
            public double Comp { get; set; }
            public double Sx { get; set; }
        }

        private static readonly Brush BrFuroDestaqueFill = Freeze(new SolidColorBrush(Color.FromArgb(95, 249, 115, 22)));
        private static readonly Brush BrFuroDestaqueStroke = Freeze(new SolidColorBrush(Color.FromRgb(234, 88, 12)));
        private static readonly Brush BrArestaDestaque = Freeze(new SolidColorBrush(Color.FromRgb(249, 115, 22)));
        private static readonly Brush BrVerticeFill = Freeze(new SolidColorBrush(Color.FromRgb(248, 250, 252)));
        private static readonly Brush BrVerticeStroke = Freeze(new SolidColorBrush(Color.FromRgb(56, 189, 248)));
        private static readonly Brush BrVerticeDestaqueFill = Freeze(new SolidColorBrush(Color.FromRgb(249, 115, 22)));
        private static readonly Brush BrLinhaX = Freeze(new SolidColorBrush(Color.FromRgb(56, 189, 248)));

        private static SolidColorBrush Freeze(SolidColorBrush b) { b.Freeze(); return b; }

        public static void Desenhar(
            Canvas canvas,
            ReadCAM cam,
            bool mostrarCorte = false,
            FaceNum? faceDestacada = null,
            HashSet<int> indicesDestacados = null,
            List<FuroHit2D> hitsSaida = null,
            bool mostrarArestasVertices = false,
            int? arestaDestacada = null,
            List<ArestaHit2D> hitsArestasSaida = null,
            List<VerticeHit2D> hitsVerticesSaida = null,
            double? linhaXDestacada = null,
            List<FaceArea2D> areasFacesSaida = null)
        {
            if (canvas == null) return;
            canvas.Children.Clear();
            if (hitsSaida != null) hitsSaida.Clear();
            if (hitsArestasSaida != null) hitsArestasSaida.Clear();
            if (hitsVerticesSaida != null) hitsVerticesSaida.Clear();
            if (areasFacesSaida != null) areasFacesSaida.Clear();
            canvas.Background = BrFundo;
            if (cam == null || cam.Formato == null || cam.Formato.Perfil == null) return;

            double w = canvas.ActualWidth > 80 ? canvas.ActualWidth : 900;
            double h = canvas.ActualHeight > 80 ? canvas.ActualHeight : 520;

            double margem = 8;
            double corpoY = margem;
            double corpoH = Math.Max(140, h - corpoY - margem);
            double colDirW = mostrarCorte ? Math.Max(156, Math.Min(186, w * 0.22)) : 0;
            double gapCol = mostrarCorte ? 6 : 0;
            double areaVistasW = Math.Max(240, w - margem * 2 - colDirW - gapCol);
            double painelDirX = margem + areaVistasW + gapCol;

            var facesVisiveis = new List<Tuple<string, Face, double, bool>>();
            var f2 = (cam.Formato.Perfil.Faces > 1 ? cam.Formato.GetLIV2_MesaParaChapa() : null) ?? cam.Formato.LIV2;
            var f1 = cam.Formato.LIV1;
            var f3 = (cam.Formato.Perfil.Faces > 2 ? cam.Formato.GetLIV3_MesaParaChapa() : null) ?? cam.Formato.LIV3;
            var f4 = cam.Formato.LIV4;

            if (TemGeometriaFace(f2)) facesVisiveis.Add(Tuple.Create("LIV2 — Mesa Superior", f2, 1.0, true));
            if (TemGeometriaFace(f1)) facesVisiveis.Add(Tuple.Create("LIV1 — Alma / Chapa", f1, 1.45, false));
            if (TemGeometriaFace(f3)) facesVisiveis.Add(Tuple.Create("LIV3 — Mesa Inferior", f3, 1.0, false));
            if (TemGeometriaFace(f4)) facesVisiveis.Add(Tuple.Create("LIV4", f4, 0.9, false));

            var soldasTodas = new List<Tuple<string, Solda>>();
            int idxLetra = 0;
            foreach (var fv in facesVisiveis)
            {
                if (fv.Item2.Soldas != null)
                {
                    foreach (var s in fv.Item2.Soldas)
                    {
                        if (s == null || s.Tipo == TAB_CAM_TIPO_SOLDA._) continue;
                        string letra = ((char)('A' + (idxLetra % 26))).ToString();
                        idxLetra++;
                        soldasTodas.Add(Tuple.Create(letra, s));
                    }
                }
            }

            AddRect(canvas, margem, corpoY, areaVistasW, corpoH, BrFundo, BrBorda, 1, 4);

            if (facesVisiveis.Count > 0)
            {
                double somaPesos = facesVisiveis.Sum(x => x.Item3);
                double gap = 6;
                double alturaUtil = Math.Max(60, corpoH - gap * (facesVisiveis.Count + 1));
                double curY = corpoY + gap;

                double compRef = Math.Max(100, facesVisiveis.Max(x => x.Item2.Comprimento > 0 ? x.Item2.Comprimento : cam.Comprimento));

                foreach (var fv in facesVisiveis)
                {
                    double fh = alturaUtil * (fv.Item3 / somaPesos);
                    DesenharFace(canvas, cam, fv.Item2, fv.Item1, margem + 6, curY, areaVistasW - 12, fh, compRef, soldasTodas, fv.Item4, faceDestacada, indicesDestacados, hitsSaida, mostrarArestasVertices, arestaDestacada, hitsArestasSaida, hitsVerticesSaida, linhaXDestacada, areasFacesSaida);
                    curY += fh + gap;
                }
            }

            if (mostrarCorte) DesenharPainelDireito(canvas, cam, painelDirX, corpoY, colDirW, corpoH, soldasTodas);
        }

        private static bool TemGeometriaFace(Face face)
        {
            if (face == null) return false;
            if (PoligonoTemArea(face.Liv)) return true;
            if (PoligonoTemArea(face.LivSegmentada)) return true;
            if (face.Furacoes != null && face.Furacoes.Count > 0) return true;
            if (face.RecortesInternos != null && face.RecortesInternos.Count > 0) return true;
            if (face.Soldas != null && face.Soldas.Any(s => s != null && s.Tipo != TAB_CAM_TIPO_SOLDA._)) return true;
            return false;
        }

        private static bool PoligonoTemArea(IList<Liv> pts)
        {
            if (pts == null || pts.Count < 3) return false;
            double minX = double.MaxValue, maxX = double.MinValue;
            double minY = double.MaxValue, maxY = double.MinValue;
            for (int i = 0; i < pts.Count; i++)
            {
                var liv = pts[i];
                if (liv == null || liv.Origem == null) continue;
                var p = liv.Origem;
                if (p.X < minX) minX = p.X;
                if (p.X > maxX) maxX = p.X;
                if (p.Y < minY) minY = p.Y;
                if (p.Y > maxY) maxY = p.Y;
            }
            return (maxX - minX) > 0.5 && (maxY - minY) > 0.5;
        }

        private static void DesenharFace(
            Canvas canvas,
            ReadCAM cam,
            Face face,
            string titulo,
            double x,
            double y,
            double w,
            double h,
            double compRef,
            List<Tuple<string, Solda>> soldasTodas, bool ehVistaSuperior = false,
            FaceNum? faceDestacada = null, HashSet<int> indicesDestacados = null, List<FuroHit2D> hitsSaida = null,
            bool mostrarArestasVertices = false, int? arestaDestacada = null,
            List<ArestaHit2D> hitsArestasSaida = null, List<VerticeHit2D> hitsVerticesSaida = null,
            double? linhaXDestacada = null, List<FaceArea2D> areasFacesSaida = null)
        {
            double comp = face.Comprimento > 0 ? face.Comprimento : Math.Max(cam.Comprimento, 100);
            double larg = face.Largura > 0 ? face.Largura : Math.Max(cam.Formato.Perfil.Altura, 50);

            int qtdFuros = face.Furacoes != null ? face.Furacoes.Count : 0;
            int qtdRecInt = face.RecortesInternos != null ? face.RecortesInternos.Count : 0;
            int qtdDobras = face.Dobras != null ? face.Dobras.Count : 0;
            int qtdSoldas = face.Soldas != null ? face.Soldas.Count(s => s != null && s.Tipo != TAB_CAM_TIPO_SOLDA._) : 0;

            string extras = "";
            if (qtdRecInt > 0) extras += ", " + qtdRecInt + " rec. int.";
            if (qtdDobras > 0) extras += ", " + qtdDobras + " dobras";
            if (qtdSoldas > 0) extras += ", " + qtdSoldas + " soldas";

            string info = string.Format(CultureInfo.InvariantCulture, "{0}  ({1:0} x {2:0} mm | {3} furos{4})",
                titulo, comp, larg, qtdFuros, extras);
            AddText(canvas, info, x + 4, y + 1, 9.0, FontWeights.SemiBold, BrTextoSuave);

            double padL = 44;
            double padR = 46;
            double padT = 28;
            double padB = 22;

            double dx = x + padL;
            double dy = y + padT;
            double dwMax = Math.Max(80, w - padL - padR);
            double dh = Math.Max(26, h - padT - padB);

            var ptsContorno = DiscretizarLiv2D(face.LivSegmentada != null && face.LivSegmentada.Count >= 3
                ? (IList<Liv>)face.LivSegmentada : face.Liv);

            // Calcula faixa real [minY, maxY] da face (preserva faces centradas -B/2..+B/2 e negativas -H..0 sem dobrar com Math.Abs)
            double minY = -larg;
            double maxY = 0;
            if (ptsContorno.Count >= 3)
            {
                minY = ptsContorno.Min(pt => pt.Y);
                maxY = ptsContorno.Max(pt => pt.Y);
                if (maxY - minY < 0.5) { minY = -larg; maxY = 0; }
            }
            double spanY = Math.Max(maxY - minY, 1.0);

            double sx = dwMax / Math.Max(compRef, 1.0);
            double dw = comp * sx;
            double sy = dh / spanY;

            Func<double, double> mapX = vx => dx + Math.Max(0, Math.Min(compRef, vx)) * sx;
            // 3o diedro: na vista superior (LIV2), o ponto zero (UCS) fica embaixo e as coordenadas crescem debaixo para cima
            bool origemNoMinY = minY >= -0.5 && maxY > 0.5;
            Func<double, double> mapY;
            if (ehVistaSuperior)
            {
                mapY = origemNoMinY
                    ? (Func<double, double>)(vy => dy + Math.Max(0, Math.Min(spanY, maxY - vy)) * sy)
                    : (Func<double, double>)(vy => dy + Math.Max(0, Math.Min(spanY, vy - minY)) * sy);
            }
            else
            {
                mapY = origemNoMinY
                    ? (Func<double, double>)(vy => dy + Math.Max(0, Math.Min(spanY, vy - minY)) * sy)
                    : (Func<double, double>)(vy => dy + Math.Max(0, Math.Min(spanY, maxY - vy)) * sy);
            }

            if (areasFacesSaida != null)
            {
                areasFacesSaida.Add(new FaceArea2D
                {
                    Face = face.FaceNum,
                    Dx = dx,
                    Dy = dy,
                    Dw = dw,
                    Dh = dh,
                    Comp = comp,
                    Sx = sx
                });
            }

            if (ptsContorno.Count >= 3)
            {
                var pg = new Polygon
                {
                    Fill = BrPecaFill,
                    Stroke = BrPecaStroke,
                    StrokeThickness = 1.5,
                    StrokeLineJoin = PenLineJoin.Round
                };
                foreach (var pt in ptsContorno)
                {
                    pg.Points.Add(new Point(mapX(pt.X), mapY(pt.Y)));
                }
                canvas.Children.Add(pg);
            }
            else
            {
                AddRect(canvas, dx, dy, dw, dh, BrPecaFill, BrPecaStroke, 1.5, 0);
            }

            if (face.RecortesInternos != null && face.RecortesInternos.Count > 0)
            {
                foreach (var rec in face.RecortesInternos)
                {
                    var ptsRec = DiscretizarLiv2D(rec.Coordenadas);
                    if (ptsRec.Count < 3) continue;

                    var pgRec = new Polygon
                    {
                        Fill = BrFundo,
                        Stroke = BrRecorteInt,
                        StrokeThickness = 1.6,
                        StrokeLineJoin = PenLineJoin.Round
                    };

                    double minRx = double.MaxValue, maxRx = double.MinValue;
                    double minRy = double.MaxValue, maxRy = double.MinValue;
                    foreach (var pt in ptsRec)
                    {
                        pgRec.Points.Add(new Point(mapX(pt.X), mapY(pt.Y)));
                        if (pt.X < minRx) minRx = pt.X;
                        if (pt.X > maxRx) maxRx = pt.X;
                        if (pt.Y < minRy) minRy = pt.Y;
                        if (pt.Y > maxRy) maxRy = pt.Y;
                    }
                    canvas.Children.Add(pgRec);

                    double recW = maxRx - minRx;
                    double recH = maxRy - minRy;
                    double cxPx = mapX((minRx + maxRx) * 0.5);
                    double cyPx = mapY((minRy + maxRy) * 0.5);
                    string tagRec = Math.Abs(recW - recH) <= 2.0 && rec.Coordenadas.Any(c => c.Raio > 0.05)
                        ? string.Format(CultureInfo.InvariantCulture, "Ø{0:0}", recW)
                        : string.Format(CultureInfo.InvariantCulture, "{0:0}x{1:0}", recW, recH);
                    AddText(canvas, tagRec, cxPx - 16, cyPx - 6, 8.5, FontWeights.Bold, BrRecorteInt);
                }
            }

            if (face.Dobras != null && face.Dobras.Count > 0)
            {
                foreach (var dob in face.Dobras)
                {
                    double yRaw = dob.Linha.P1.Y;
                    if (yRaw <= minY + 0.1 || yRaw >= maxY - 0.1) continue;
                    double py = mapY(yRaw);
                    canvas.Children.Add(new Line
                    {
                        X1 = dx, Y1 = py, X2 = dx + dw, Y2 = py,
                        Stroke = BrDobra, StrokeThickness = 1.2,
                        StrokeDashArray = new DoubleCollection { 6, 3 }
                    });
                    AddText(canvas, string.Format(CultureInfo.InvariantCulture, "Dobra Y={0:0} ({1:0}°)", Math.Abs(yRaw), dob.Angulo),
                        dx + 6, py - 11, 7.8, FontWeights.Normal, BrDobra);
                }
            }

            if (face.Soldas != null && face.Soldas.Count > 0)
            {
                foreach (var s in face.Soldas)
                {
                    if (s == null || s.Tipo == TAB_CAM_TIPO_SOLDA._) continue;
                    double sx1 = mapX(s.Linha.P1.X);
                    double sy1 = mapY(s.Linha.P1.Y);
                    double sx2 = mapX(s.Linha.P2.X);
                    double sy2 = mapY(s.Linha.P2.Y);

                    canvas.Children.Add(new Line
                    {
                        X1 = sx1, Y1 = sy1, X2 = sx2, Y2 = sy2,
                        Stroke = BrSolda, StrokeThickness = 3.0,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round
                    });

                    var tagMatch = soldasTodas.FirstOrDefault(t => ReferenceEquals(t.Item2, s));
                    string letra = tagMatch != null ? tagMatch.Item1 : "W";
                    double mx = (sx1 + sx2) * 0.5;
                    double my = (sy1 + sy2) * 0.5;
                    var circ = new Ellipse { Width = 14, Height = 14, Fill = BrFundo, Stroke = BrSolda, StrokeThickness = 1.2 };
                    Canvas.SetLeft(circ, mx - 7);
                    Canvas.SetTop(circ, my - 7);
                    canvas.Children.Add(circ);
                    AddText(canvas, letra, mx - 3.5, my - 6.5, 8.5, FontWeights.Bold, BrSolda);
                }
            }

            if (mostrarArestasVertices && face.FaceNum == FaceNum.LIV1)
            {
                var verts = cam.GetVertices();
                if (verts != null && verts.Count >= 3)
                {
                    int nVerts = verts.Count;
                    for (int i = 0; i < nVerts; i++)
                    {
                        var v1 = verts[i];
                        var v2 = verts[(i + 1) % nVerts];
                        double ax1 = mapX(v1.Origem.X);
                        double ay1 = mapY(v1.Origem.Y);
                        double ax2 = mapX(v2.Origem.X);
                        double ay2 = mapY(v2.Origem.Y);
                        bool ehArco = Math.Abs(v1.Raio) > 0.001;

                        if (hitsArestasSaida != null)
                        {
                            hitsArestasSaida.Add(new ArestaHit2D
                            {
                                Indice = i,
                                X1 = ax1,
                                Y1 = ay1,
                                X2 = ax2,
                                Y2 = ay2,
                                Arco = ehArco
                            });
                        }

                        bool selAresta = arestaDestacada.HasValue && arestaDestacada.Value == i;
                        if (selAresta)
                        {
                            canvas.Children.Add(new Line
                            {
                                X1 = ax1, Y1 = ay1, X2 = ax2, Y2 = ay2,
                                Stroke = BrArestaDestaque,
                                StrokeThickness = 4.6,
                                StrokeStartLineCap = PenLineCap.Round,
                                StrokeEndLineCap = PenLineCap.Round,
                                IsHitTestVisible = false
                            });
                        }

                        double mx = (ax1 + ax2) * 0.5;
                        double my = (ay1 + ay2) * 0.5;
                        string rotA = "A" + (i + 1);
                        if (selAresta)
                        {
                            AddRect(canvas, mx - 12, my - 9, 24, 16, BrArestaDestaque, BrVerticeFill, 1.0, 4);
                            AddText(canvas, rotA, mx - 7, my - 7.5, 9.0, FontWeights.Bold, BrFundo);
                        }
                        else
                        {
                            AddRect(canvas, mx - 10, my - 7, 20, 13, BrPainelBg, BrBorda, 0.8, 3);
                            AddText(canvas, rotA, mx - 6, my - 6, 7.8, FontWeights.SemiBold, BrTextoSuave);
                        }
                    }

                    int? vSel1 = arestaDestacada.HasValue ? (int?)(arestaDestacada.Value % nVerts) : null;
                    int? vSel2 = arestaDestacada.HasValue ? (int?)((arestaDestacada.Value + 1) % nVerts) : null;

                    for (int i = 0; i < nVerts; i++)
                    {
                        var v = verts[i];
                        double vx = mapX(v.Origem.X);
                        double vy = mapY(v.Origem.Y);
                        if (hitsVerticesSaida != null)
                        {
                            hitsVerticesSaida.Add(new VerticeHit2D { Indice = i, Cx = vx, Cy = vy });
                        }

                        bool ehV1 = vSel1.HasValue && vSel1.Value == i;
                        bool ehV2 = vSel2.HasValue && vSel2.Value == i;
                        bool destV = ehV1 || ehV2;
                        double diam = destV ? 11.0 : 8.0;
                        var elV = new Ellipse
                        {
                            Width = diam,
                            Height = diam,
                            Fill = ehV1 ? BrVerticeDestaqueFill : (ehV2 ? BrSolda : BrVerticeFill),
                            Stroke = destV ? BrVerticeFill : BrVerticeStroke,
                            StrokeThickness = destV ? 2.0 : 1.5,
                            IsHitTestVisible = false
                        };
                        Canvas.SetLeft(elV, vx - diam * 0.5);
                        Canvas.SetTop(elV, vy - diam * 0.5);
                        canvas.Children.Add(elV);

                        AddText(canvas, "V" + (i + 1), vx + 6, vy - 11, destV ? 9.2 : 8.0,
                            destV ? FontWeights.Bold : FontWeights.SemiBold,
                            ehV1 ? BrArestaDestaque : (ehV2 ? BrSolda : BrVerticeStroke));
                    }
                }
            }

            if (linhaXDestacada.HasValue && face.FaceNum == FaceNum.LIV1)
            {
                double lx = mapX(linhaXDestacada.Value);
                canvas.Children.Add(new Line
                {
                    X1 = lx, Y1 = dy - 10, X2 = lx, Y2 = dy + dh + 10,
                    Stroke = BrLinhaX,
                    StrokeThickness = 1.8,
                    StrokeDashArray = new DoubleCollection { 5, 3 },
                    IsHitTestVisible = false
                });
                string tagX0 = string.Format(CultureInfo.InvariantCulture, "X0 = {0:0}", linhaXDestacada.Value);
                AddRect(canvas, lx - 30, dy - 22, 60, 15, BrPainelBg, BrLinhaX, 1.0, 3);
                AddText(canvas, tagX0, lx - 25, dy - 20, 8.2, FontWeights.Bold, BrLinhaX);
            }

            if (face.Furacoes != null && face.Furacoes.Count > 0)
            {
                var gruposX = new List<double>();
                for (int idxFuro = 0; idxFuro < face.Furacoes.Count; idxFuro++)
                {
                    var fr = face.Furacoes[idxFuro];
                    double fx = mapX(fr.Origem.X);
                    double fyVal = fr.Origem.Y;
                    if (maxY <= 0.5 && minY < -0.5 && fyVal > 0.5) fyVal = -fyVal;
                    else if (minY >= -0.5 && maxY > 0.5 && fyVal < -0.5) fyVal = -fyVal;
                    double fy = mapY(fyVal);
                    double rPx = Math.Max(3.2, Math.Min(9.0, (fr.Diametro * 0.5) * Math.Min(sx, sy)));

                    if (hitsSaida != null)
                    {
                        hitsSaida.Add(new FuroHit2D { Face = face.FaceNum, Indice = idxFuro, Cx = fx, Cy = fy, RaioPx = rPx });
                    }

                    bool destacado = faceDestacada.HasValue && faceDestacada.Value == face.FaceNum
                        && indicesDestacados != null && indicesDestacados.Contains(idxFuro);

                    var corFill = destacado ? BrFuroDestaqueFill : BrFuroFill;
                    var corStroke = destacado ? BrFuroDestaqueStroke : BrFuro;
                    double espStroke = destacado ? 2.4 : 1.4;

                    if (destacado)
                    {
                        double rHalo = rPx + 5.0;
                        var halo = new Ellipse
                        {
                            Width = rHalo * 2, Height = rHalo * 2,
                            Fill = BrFuroDestaqueFill,
                            Stroke = BrFuroDestaqueStroke,
                            StrokeThickness = 1.6,
                            StrokeDashArray = new DoubleCollection { 3, 2 }
                        };
                        Canvas.SetLeft(halo, fx - rHalo);
                        Canvas.SetTop(halo, fy - rHalo);
                        canvas.Children.Add(halo);
                    }

                    if (fr.Oblongo > 0.5)
                    {
                        double wObl = Math.Max(rPx * 2 + 4, (fr.Diametro + fr.Oblongo) * sx);
                        double hObl = rPx * 2;
                        var rect = new Rectangle
                        {
                            Width = wObl, Height = hObl, RadiusX = rPx, RadiusY = rPx,
                            Fill = corFill, Stroke = corStroke, StrokeThickness = espStroke,
                            RenderTransformOrigin = new Point(0.5, 0.5),
                            RenderTransform = new RotateTransform(ehVistaSuperior ? fr.Angulo : -fr.Angulo)
                        };
                        Canvas.SetLeft(rect, fx - wObl * 0.5);
                        Canvas.SetTop(rect, fy - hObl * 0.5);
                        canvas.Children.Add(rect);
                    }
                    else
                    {
                        var el = new Ellipse { Width = rPx * 2, Height = rPx * 2, Fill = corFill, Stroke = corStroke, StrokeThickness = espStroke };
                        Canvas.SetLeft(el, fx - rPx);
                        Canvas.SetTop(el, fy - rPx);
                        canvas.Children.Add(el);
                    }

                    AddLine(canvas, fx - rPx - (destacado ? 6 : 2), fy, fx + rPx + (destacado ? 6 : 2), fy, corStroke, destacado ? 1.3 : 0.7);
                    AddLine(canvas, fx, fy - rPx - (destacado ? 6 : 2), fx, fy + rPx + (destacado ? 6 : 2), corStroke, destacado ? 1.3 : 0.7);

                    if (!gruposX.Any(gx => Math.Abs(gx - fr.Origem.X) < 1.0))
                        gruposX.Add(fr.Origem.X);
                }

                gruposX.Sort();
                double ultimoPx = -999;
                foreach (var gx in gruposX)
                {
                    double fx = mapX(gx);
                    if (fx - ultimoPx < 24) continue;
                    ultimoPx = fx;
                    AddLine(canvas, fx, dy - 2, fx, dy - 10, BrCotaLinha, 0.7);
                    AddText(canvas, gx.ToString("0", CultureInfo.InvariantCulture), fx - 8, dy - 21, 7.8, FontWeights.Normal, BrCotaTexto);
                }
            }

            double cotaBotY = dy + dh + 9;
            AddLine(canvas, dx, cotaBotY, dx + dw, cotaBotY, BrCotaLinha, 0.8);
            AddLine(canvas, dx, cotaBotY - 3, dx, cotaBotY + 3, BrCotaLinha, 0.8);
            AddLine(canvas, dx + dw, cotaBotY - 3, dx + dw, cotaBotY + 3, BrCotaLinha, 0.8);
            AddText(canvas, comp.ToString("0", CultureInfo.InvariantCulture), dx + dw * 0.5 - 14, cotaBotY - 11, 8.5, FontWeights.SemiBold, BrCotaTexto);

            double cotaDirX = dx + dw + 10;
            AddLine(canvas, cotaDirX, dy, cotaDirX, dy + dh, BrCotaLinha, 0.8);
            AddLine(canvas, cotaDirX - 3, dy, cotaDirX + 3, dy, BrCotaLinha, 0.8);
            AddLine(canvas, cotaDirX - 3, dy + dh, cotaDirX + 3, dy + dh, BrCotaLinha, 0.8);
            AddText(canvas, larg.ToString("0", CultureInfo.InvariantCulture), cotaDirX + 4, dy + dh * 0.5 - 6, 8.5, FontWeights.SemiBold, BrCotaTexto);

            if (ehVistaSuperior)
                DesenharUCSIcon2D(canvas, dx, dy + dh, 20, true);
            else
                DesenharUCSIcon2D(canvas, dx, dy, 20, false);
        }

        private static void DesenharUCSIcon2D(Canvas canvas, double ox, double oy, double tam, bool yParaCima = false)
        {
            AddLine(canvas, ox, oy, ox + tam, oy, BrUcsX, 1.8);
            var setaX = new Polygon { Fill = BrUcsX };
            setaX.Points.Add(new Point(ox + tam + 4, oy));
            setaX.Points.Add(new Point(ox + tam - 1, oy - 3));
            setaX.Points.Add(new Point(ox + tam - 1, oy + 3));
            canvas.Children.Add(setaX);
            AddText(canvas, "X", ox + tam + 6, oy - 7, 8.0, FontWeights.Bold, BrUcsX);

            if (yParaCima)
            {
                AddLine(canvas, ox, oy, ox, oy - tam, BrUcsY, 1.8);
                var setaY = new Polygon { Fill = BrUcsY };
                setaY.Points.Add(new Point(ox, oy - tam - 4));
                setaY.Points.Add(new Point(ox - 3, oy - tam + 1));
                setaY.Points.Add(new Point(ox + 3, oy - tam + 1));
                canvas.Children.Add(setaY);
                AddText(canvas, "Y", ox - 11, oy - tam - 5, 8.0, FontWeights.Bold, BrUcsY);
            }
            else
            {
                AddLine(canvas, ox, oy, ox, oy + tam, BrUcsY, 1.8);
                var setaY = new Polygon { Fill = BrUcsY };
                setaY.Points.Add(new Point(ox, oy + tam + 4));
                setaY.Points.Add(new Point(ox - 3, oy + tam - 1));
                setaY.Points.Add(new Point(ox + 3, oy + tam - 1));
                canvas.Children.Add(setaY);
                AddText(canvas, "Y", ox - 11, oy + tam - 3, 8.0, FontWeights.Bold, BrUcsY);
            }

            AddRect(canvas, ox - 2.5, oy - 2.5, 5, 5, BrFundo, BrTextoClaro, 1.1, 0);
        }

        /// <summary>
        /// Desenha o corte / secao transversal compacto dentro de um Canvas dedicado (usado no canto superior direito do 3D e do 2D).
        /// </summary>
        public static void DesenharCorteCompacto(Canvas canvas, ReadCAM cam)
        {
            if (canvas == null) return;
            canvas.Children.Clear();
            if (cam == null || cam.Formato == null || cam.Formato.Perfil == null) return;

            double w = canvas.ActualWidth > 40 ? canvas.ActualWidth : (canvas.Width > 40 ? canvas.Width : 114);
            double h = canvas.ActualHeight > 40 ? canvas.ActualHeight : (canvas.Height > 40 ? canvas.Height : 102);

            AddText(canvas, "CORTE", 6, 3, 8.0, FontWeights.Bold, BrTextoSuave);
            DesenharSecaoTransversal(canvas, cam, 4, 15, w - 8, h - 18);
        }

        private static bool EhDobradoParaPlanificada(ReadCAM cam)
        {
            if (cam == null || cam.Formato == null || cam.Formato.Perfil == null) return false;
            if (cam.Formato.LIV1 != null && cam.Formato.LIV1.Dobras != null && cam.Formato.LIV1.Dobras.Count > 0)
                return true;
            var p = cam.Formato.Perfil;
            return p.Familia == CAM_FAMILIA.Dobrado ||
                   p.Tipo == CAM_PERFIL_TIPO.U_Dobrado ||
                   
                   p.Tipo == CAM_PERFIL_TIPO.Z_Purlin ||
                   p.Tipo == CAM_PERFIL_TIPO.Z_Dobrado ||
                   p.Tipo == CAM_PERFIL_TIPO.Cartola ||
                   p.Tipo == CAM_PERFIL_TIPO.L_Dobrado;
        }

        private static void DesenharPainelDireito(
            Canvas canvas,
            ReadCAM cam,
            double x,
            double y,
            double w,
            double h,
            List<Tuple<string, Solda>> soldasTodas)
        {
            var bgCol = Freeze(new SolidColorBrush(Color.FromRgb(15, 23, 42)));
            var bgCard = Freeze(new SolidColorBrush(Color.FromRgb(22, 30, 46)));
            AddRect(canvas, x, y, w, h, bgCol, BrBorda, 1, 4);

            // Espaço no topo para o botão toggle "Detalhes" não sobrepor os cards
            double curY = y + 30;
            double pad = 5;
            double cardW = Math.Max(80, w - pad * 2);
            double disponivelH = Math.Max(80, (y + h - pad) - curY);

            bool temChanfros = soldasTodas != null && soldasTodas.Count > 0;
            bool temPlanificada = EhDobradoParaPlanificada(cam);

            int qtdCards = 1 + (temChanfros ? 1 : 0) + (temPlanificada ? 1 : 0);
            double gap = 5;
            double alturaUtil = Math.Max(60, disponivelH - gap * (qtdCards - 1));

            double hCorte = qtdCards == 1 ? Math.Min(140, alturaUtil) : Math.Max(92, Math.Min(126, alturaUtil * 0.34));
            double hPlan = temPlanificada ? Math.Max(90, Math.Min(132, (alturaUtil - hCorte) * (temChanfros ? 0.45 : 1.0))) : 0;
            double hChanfros = temChanfros ? Math.Max(78, alturaUtil - hCorte - hPlan) : 0;

            // 1) CARD CORTE / SEÇÃO TRANSVERSAL
            AddRect(canvas, x + pad, curY, cardW, hCorte, bgCard, BrBorda, 1, 4);
            AddText(canvas, "CORTE", x + pad + 6, curY + 3, 8.0, FontWeights.Bold, BrTextoSuave);
            DesenharSecaoTransversal(canvas, cam, x + pad + 4, curY + 15, cardW - 8, hCorte - 18);
            curY += hCorte + gap;

            // 2) CARD CHANFROS (desenho esquemático dos chanfros inseridos)
            if (temChanfros)
            {
                AddRect(canvas, x + pad, curY, cardW, hChanfros, bgCard, BrBorda, 1, 4);
                AddText(canvas, string.Format("CHANFROS ({0})", soldasTodas.Count), x + pad + 6, curY + 3, 8.0, FontWeights.Bold, BrSolda);

                double areaY = curY + 16;
                double areaH = Math.Max(40, hChanfros - 20);
                int maxItens = Math.Max(1, Math.Min(soldasTodas.Count, (int)Math.Floor(areaH / 46.0)));
                double itemH = Math.Min(64, (areaH - (maxItens > 1 ? (maxItens - 1) * 3 : 0) - (soldasTodas.Count > maxItens ? 13 : 0)) / maxItens);

                double espChapa = cam.Espessura > 0 ? cam.Espessura : (cam.Formato.Perfil.Esp > 0 ? cam.Formato.Perfil.Esp : 12.0);
                for (int i = 0; i < maxItens; i++)
                {
                    var item = soldasTodas[i];
                    DesenharMiniChanfro(canvas, item.Item1, item.Item2, espChapa, x + pad + 4, areaY, cardW - 8, itemH);
                    areaY += itemH + 3;
                }
                if (soldasTodas.Count > maxItens)
                {
                    AddText(canvas, string.Format("+{0} chanfro(s)...", soldasTodas.Count - maxItens),
                        x + pad + 6, areaY, 7.6, FontWeights.SemiBold, BrTextoSuave);
                }
                curY += hChanfros + gap;
            }

            // 3) CARD PLANIFICADA (quando for dobrado)
            if (temPlanificada)
            {
                AddRect(canvas, x + pad, curY, cardW, hPlan, bgCard, BrBorda, 1, 4);
                AddText(canvas, "PLANIFICADA", x + pad + 6, curY + 3, 8.0, FontWeights.Bold, BrDobra);
                DesenharPlanificada(canvas, cam, x + pad + 4, curY + 16, cardW - 8, hPlan - 19);
            }
        }

        private static void DesenharMiniChanfro(Canvas canvas, string letra, Solda s, double espChapa, double x, double y, double w, double h)
        {
            if (s == null) return;
            AddRect(canvas, x, y, w, h, BrFundo, BrBorda, 0.8, 3);

            // Badge letra (A, B...) igual ao do desenho 2D
            var circ = new Ellipse { Width = 13, Height = 13, Fill = BrPainelBg, Stroke = BrSolda, StrokeThickness = 1.1 };
            Canvas.SetLeft(circ, x + 4);
            Canvas.SetTop(circ, y + 3);
            canvas.Children.Add(circ);
            AddText(canvas, letra, x + 7.5, y + 3.5, 7.8, FontWeights.Bold, BrSolda);
            AddText(canvas, string.Format(CultureInfo.InvariantCulture, "{0}  A={1:0}°", s.Tipo, s.Angulo),
                x + 20, y + 3, 7.8, FontWeights.Bold, BrTextoClaro);

            double esp = Math.Max(espChapa, 0.5);
            double drawTop = y + 19;
            double drawBot = y + h - 6;
            double bh = Math.Max(14, drawBot - drawTop);
            double k = bh / esp;
            double x0 = x + 6;
            double xe = x + w * 0.56;

            double ang = s.Angulo > 0 ? s.Angulo : 30.0;
            double tan = Math.Tan(Math.Max(1.0, Math.Min(80.0, ang)) * Math.PI / 180.0);
            double nariz = Math.Max(0, Math.Min(esp, s.T1)) * k;
            double profTotal = Math.Max(0, Math.Min(esp, s.T > 0 ? s.T : esp)) * k - nariz;
            if (profTotal < 0) profTotal = 0;

            double cima = 0, baixo = 0;
            switch (s.Tipo)
            {
                case TAB_CAM_TIPO_SOLDA.W001:
                case TAB_CAM_TIPO_SOLDA.W002:
                    cima = profTotal;
                    break;
                case TAB_CAM_TIPO_SOLDA.W015:
                case TAB_CAM_TIPO_SOLDA.W016:
                    baixo = profTotal;
                    break;
                case TAB_CAM_TIPO_SOLDA.W005:
                case TAB_CAM_TIPO_SOLDA.W006:
                    cima = profTotal * 0.5;
                    baixo = profTotal * 0.5;
                    break;
                case TAB_CAM_TIPO_SOLDA.W007:
                case TAB_CAM_TIPO_SOLDA.W008:
                    if (s.T2 > 0 && s.T2 < esp) { baixo = Math.Min(profTotal, s.T2 * k); cima = Math.Max(0, profTotal - baixo); }
                    else { cima = profTotal / 3.0; baixo = profTotal * 2.0 / 3.0; }
                    break;
                case TAB_CAM_TIPO_SOLDA.W026:
                case TAB_CAM_TIPO_SOLDA.W027:
                    if (s.T2 > 0 && s.T2 < esp) { cima = Math.Min(profTotal, s.T2 * k); baixo = Math.Max(0, profTotal - cima); }
                    else { cima = profTotal * 2.0 / 3.0; baixo = profTotal / 3.0; }
                    break;
                default:
                    cima = profTotal;
                    break;
            }

            double dxCima = Math.Min(xe - x0 - 6, cima * tan);
            double dxBaixo = Math.Min(xe - x0 - 6, baixo * tan);

            var pg = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(x0, drawTop),
                    new Point(xe - dxCima, drawTop),
                    new Point(xe, drawTop + cima),
                    new Point(xe, drawBot - baixo),
                    new Point(xe - dxBaixo, drawBot),
                    new Point(x0, drawBot)
                },
                Fill = BrPecaFill,
                Stroke = BrPecaStroke,
                StrokeThickness = 1.3,
                StrokeLineJoin = PenLineJoin.Round
            };
            canvas.Children.Add(pg);

            if (cima > 0.5)
                AddLine(canvas, xe - dxCima, drawTop, xe, drawTop + cima, BrArestaDestaque, 2.0);
            if (baixo > 0.5)
                AddLine(canvas, xe, drawBot - baixo, xe - dxBaixo, drawBot, BrArestaDestaque, 2.0);

            canvas.Children.Add(new Line
            {
                X1 = xe, Y1 = drawTop - 3, X2 = xe, Y2 = drawBot + 3,
                Stroke = BrTextoSuave, StrokeThickness = 0.7,
                StrokeDashArray = new DoubleCollection { 2, 2 }
            });

            // Cotas à direita do chanfro
            double tx = xe + 6;
            double ty = drawTop - 1;
            AddText(canvas, string.Format(CultureInfo.InvariantCulture, "T={0:0}", s.T > 0 ? s.T : esp), tx, ty, 7.5, FontWeights.SemiBold, BrSolda);
            if (s.T1 > 0)
            {
                ty += 10;
                AddText(canvas, string.Format(CultureInfo.InvariantCulture, "T1={0:0}", s.T1), tx, ty, 7.3, FontWeights.Normal, BrCotaTexto);
            }
            if (s.T2 > 0)
            {
                ty += 10;
                AddText(canvas, string.Format(CultureInfo.InvariantCulture, "T2={0:0}", s.T2), tx, ty, 7.3, FontWeights.Normal, BrCotaTexto);
            }
        }

        private static void DesenharPlanificada(Canvas canvas, ReadCAM cam, double x, double y, double w, double h)
        {
            var p = cam.Formato.Perfil;
            double comp = cam.Comprimento > 0 ? cam.Comprimento : (cam.Formato.LIV1 != null ? cam.Formato.LIV1.Comprimento : 1000);
            double esp = cam.Espessura > 0 ? cam.Espessura : (p.Esp > 0 ? p.Esp : 2.0);

            var posDobras = new List<double>();
            double desenv = 0;

            if (cam.Formato.LIV1 != null && cam.Formato.LIV1.Dobras != null && cam.Formato.LIV1.Dobras.Count > 0)
            {
                desenv = cam.Formato.LIV1.Largura > 0 ? cam.Formato.LIV1.Largura : Math.Max(p.Altura, 100);
                foreach (var d in cam.Formato.LIV1.Dobras)
                {
                    double py = Math.Abs(d.Linha.P1.Y);
                    if (py > 0.5 && py < desenv - 0.5) posDobras.Add(py);
                }
                posDobras.Sort();
            }
            else
            {
                double H = Math.Max(p.Altura > 0 ? p.Altura : cam.Largura, 20.0);
                double bMs = p.Largura_MS > 0 ? p.Largura_MS : (p.Largura > 0 ? p.Largura : H * 0.4);
                double bMi = p.Largura_MI > 0 ? p.Largura_MI : bMs;
                double aba = p.Aba > 0 ? p.Aba : 15.0;
                var segs = new List<double>();

                if ( p.Tipo == CAM_PERFIL_TIPO.Z_Purlin)
                    segs.AddRange(new[] { aba, bMs, H, bMi, aba });
                else if (p.Tipo == CAM_PERFIL_TIPO.Cartola)
                    segs.AddRange(new[] { aba, H, bMs, H, aba });
                else if (p.Tipo == CAM_PERFIL_TIPO.L_Dobrado)
                    segs.AddRange(new[] { bMs, H });
                else
                    segs.AddRange(new[] { bMs, H, bMi });

                double acum = 0;
                for (int i = 0; i < segs.Count; i++)
                {
                    acum += segs[i];
                    if (i < segs.Count - 1) posDobras.Add(acum);
                }
                desenv = acum;
            }

            double rodapeH = 16;
            double drawW = Math.Max(40, w - 12);
            double drawH = Math.Max(26, h - rodapeH - 8);
            double rx = x + 6;
            double ry = y + 3;

            AddRect(canvas, rx, ry, drawW, drawH, BrPecaFill, BrPecaStroke, 1.4, 0);

            if (desenv > 0.5 && posDobras.Count > 0)
            {
                foreach (double pos in posDobras)
                {
                    double ly = ry + (pos / desenv) * drawH;
                    canvas.Children.Add(new Line
                    {
                        X1 = rx + 1, Y1 = ly, X2 = rx + drawW - 1, Y2 = ly,
                        Stroke = BrDobra,
                        StrokeThickness = 1.2,
                        StrokeDashArray = new DoubleCollection { 4, 2 }
                    });
                }
            }

            string resumo = string.Format(CultureInfo.InvariantCulture, "Desenv: {0:0} x {1:0} (#{2:0.##})", desenv, comp, esp);
            AddText(canvas, resumo, x + 4, y + h - 14, 7.8, FontWeights.SemiBold, BrCotaTexto);
        }

        private static void DesenharSecaoTransversal(Canvas canvas, ReadCAM cam, double x, double y, double w, double h)
        {
            var p = cam.Formato.Perfil;
            double rodapeH = 16;
            double drawW = Math.Max(28, w - 10);
            double drawH = Math.Max(28, h - rodapeH - 6);
            double drawX = x + 5;
            double drawY = y + 2;

            double H = Math.Max(p.Altura > 0 ? p.Altura : cam.Largura, 5.0);
            double bMs = p.Largura_MS > 0 ? p.Largura_MS : (p.Largura > 0 ? p.Largura : H * 0.5);
            double bMi = p.Largura_MI > 0 ? p.Largura_MI : bMs;
            double tw = Math.Max(p.Esp > 0 ? p.Esp : (cam.Espessura > 0 ? cam.Espessura : 2.0), 0.5);
            double tf = Math.Max(p.Esp_MS > 0 ? p.Esp_MS : tw, 0.5);
            double tfi = Math.Max(p.Esp_MI > 0 ? p.Esp_MI : tf, 0.5);
            double aba = Math.Max(p.Aba > 0 ? p.Aba : 15.0, 5.0);

            bool temDobrasLiv1 = cam.Formato.LIV1 != null && cam.Formato.LIV1.Dobras != null && cam.Formato.LIV1.Dobras.Count > 0;
            bool ehChapaOuDobradoComDobras = temDobrasLiv1 && (p.Familia == CAM_FAMILIA.Chapa || p.Familia == CAM_FAMILIA.Dobrado)
                && (p.Tipo == CAM_PERFIL_TIPO.Chapa || p.Tipo == CAM_PERFIL_TIPO.Chapa_Xadrez || p.Tipo == CAM_PERFIL_TIPO.Barra_Chata);

            if (ehChapaOuDobradoComDobras)
            {
                DesenharSecaoPorDobras(canvas, cam.Formato.LIV1, drawX, drawY, drawW, drawH);
            }
            else if (p.Tipo == CAM_PERFIL_TIPO.Tubo_Redondo)
            {
                double dPx = Math.Min(drawW, drawH) * 0.86;
                double cx = drawX + drawW * 0.5;
                double cy = drawY + drawH * 0.5;
                double rExt = dPx * 0.5;
                double tPx = Math.Max(2.2, Math.Min(rExt * 0.45, (tw / H) * dPx));
                double rInt = Math.Max(2.0, rExt - tPx);

                var gg = new GeometryGroup { FillRule = FillRule.EvenOdd };
                gg.Children.Add(new EllipseGeometry(new Point(cx, cy), rExt, rExt));
                gg.Children.Add(new EllipseGeometry(new Point(cx, cy), rInt, rInt));
                canvas.Children.Add(new System.Windows.Shapes.Path { Data = gg, Fill = BrPecaFill, Stroke = BrPecaStroke, StrokeThickness = 1.6 });
            }
            else if (p.Tipo == CAM_PERFIL_TIPO.Barra_Redonda)
            {
                double dPx = Math.Min(drawW, drawH) * 0.78;
                double cx = drawX + drawW * 0.5;
                double cy = drawY + drawH * 0.5;
                var el = new Ellipse { Width = dPx, Height = dPx, Fill = BrPecaFill, Stroke = BrPecaStroke, StrokeThickness = 1.6 };
                Canvas.SetLeft(el, cx - dPx * 0.5);
                Canvas.SetTop(el, cy - dPx * 0.5);
                canvas.Children.Add(el);
            }
            else if (p.Tipo == CAM_PERFIL_TIPO.Chapa || p.Tipo == CAM_PERFIL_TIPO.Chapa_Xadrez || p.Tipo == CAM_PERFIL_TIPO.Barra_Chata)
            {
                double rw = drawW * 0.86;
                double rh = Math.Max(4.5, Math.Min(drawH * 0.35, (tw / Math.Max(H, 10.0)) * rw * 4.0));
                AddRect(canvas, drawX + (drawW - rw) * 0.5, drawY + (drawH - rh) * 0.5, rw, rh, BrPecaFill, BrPecaStroke, 1.6, 0);
            }
            else if (p.Tipo == CAM_PERFIL_TIPO.Tubo_Quadrado)
            {
                double bT = Math.Max(bMs, 5.0);
                double esc = Math.Min(drawW / bT, drawH / H) * 0.86;
                double rw = bT * esc, rh = H * esc;
                double rx = drawX + (drawW - rw) * 0.5;
                double ry = drawY + (drawH - rh) * 0.5;
                double tPx = Math.Max(2.2, Math.Min(Math.Min(rw, rh) * 0.3, tw * esc));

                var gg = new GeometryGroup { FillRule = FillRule.EvenOdd };
                gg.Children.Add(new RectangleGeometry(new Rect(rx, ry, rw, rh)));
                gg.Children.Add(new RectangleGeometry(new Rect(rx + tPx, ry + tPx, Math.Max(2, rw - 2 * tPx), Math.Max(2, rh - 2 * tPx))));
                canvas.Children.Add(new System.Windows.Shapes.Path { Data = gg, Fill = BrPecaFill, Stroke = BrPecaStroke, StrokeThickness = 1.5 });
            }
            else if (p.Tipo == CAM_PERFIL_TIPO.Caixao)
            {
                double bMax = Math.Max(bMs, bMi);
                double entre = p.Caixao_Entre_Almas > 0 ? p.Caixao_Entre_Almas : bMax * 0.6;
                double esc = Math.Min(drawW / Math.Max(bMax, 10), drawH / H) * 0.86;
                double cx = drawX + drawW * 0.5;
                double cy = drawY + drawH * 0.5;
                double rh = H * esc;
                double wTop = bMs * esc, wBot = bMi * esc;
                double tTop = Math.Max(2.2, tf * esc), tBot = Math.Max(2.2, tfi * esc), tW = Math.Max(2.0, tw * esc);
                double halfEntre = Math.Min((Math.Min(wTop, wBot) - tW) * 0.48, entre * 0.5 * esc);

                AddRect(canvas, cx - wTop * 0.5, cy - rh * 0.5, wTop, tTop, BrPecaFill, BrPecaStroke, 1.3, 0);
                AddRect(canvas, cx - wBot * 0.5, cy + rh * 0.5 - tBot, wBot, tBot, BrPecaFill, BrPecaStroke, 1.3, 0);
                AddRect(canvas, cx - halfEntre - tW * 0.5, cy - rh * 0.5 + tTop, tW, Math.Max(2, rh - tTop - tBot), BrPecaFill, BrPecaStroke, 1.2, 0);
                AddRect(canvas, cx + halfEntre - tW * 0.5, cy - rh * 0.5 + tTop, tW, Math.Max(2, rh - tTop - tBot), BrPecaFill, BrPecaStroke, 1.2, 0);
            }
            else if (p.Tipo == CAM_PERFIL_TIPO.Cartola)
            {
                double halfTop = bMs * 0.5;
                double ext = halfTop + aba;
                var pts = new List<Point>
                {
                    new Point(-ext, H),
                    new Point(-halfTop, H),
                    new Point(-halfTop, 0),
                    new Point(halfTop, 0),
                    new Point(halfTop, H),
                    new Point(ext, H)
                };
                DesenharPolilinhaSecao(canvas, pts, drawX, drawY, drawW, drawH, Math.Max(2.4, Math.Min(4.0, tw * 0.8)));
            }
            else if (p.Tipo == CAM_PERFIL_TIPO.L_Dobrado || p.Tipo == CAM_PERFIL_TIPO.L_Laminado)
            {
                double bL = Math.Max(bMs, 5.0);
                double tVis = Math.Max(Math.Min(H, bL) * 0.08, tw);
                var pts = new List<Point>
                {
                    new Point(0, 0),
                    new Point(tVis, 0),
                    new Point(tVis, H - tVis),
                    new Point(bL, H - tVis),
                    new Point(bL, H),
                    new Point(0, H)
                };
                DesenharPoligonoSecao(canvas, pts, drawX, drawY, drawW, drawH);
            }
            else if (p.Tipo == CAM_PERFIL_TIPO.U_Dobrado || p.Tipo == CAM_PERFIL_TIPO.UNP || p.Tipo == CAM_PERFIL_TIPO.UAP)
            {
                double bU = Math.Max(bMs, 5.0);
                double tW = Math.Max(Math.Min(H, bU) * 0.07, tw);
                double tF = Math.Max(Math.Min(H, bU) * 0.08, tf);
                var pts = new List<Point>
                {
                    new Point(0, 0), new Point(bU, 0), new Point(bU, tF),
                    new Point(tW, tF), new Point(tW, H - tF),
                    new Point(bU, H - tF), new Point(bU, H), new Point(0, H)
                };
                DesenharPoligonoSecao(canvas, pts, drawX, drawY, drawW, drawH);
            }
            else if (p.Tipo == CAM_PERFIL_TIPO.C_Enrigecido)
            {
                double bC = Math.Max(bMs, 5.0);
                var pts = new List<Point>
                {
                    new Point(bC, aba),
                    new Point(bC, 0),
                    new Point(0, 0),
                    new Point(0, H),
                    new Point(bC, H),
                    new Point(bC, H - aba)
                };
                DesenharPolilinhaSecao(canvas, pts, drawX, drawY, drawW, drawH, Math.Max(2.5, Math.Min(4.0, tw * 0.9)));
            }
            else if (p.Tipo == CAM_PERFIL_TIPO.Z_Purlin || p.Tipo == CAM_PERFIL_TIPO.Z_Dobrado || p.Tipo == CAM_PERFIL_TIPO.Z_Laminado)
            {
                var pts = new List<Point>();
                if (p.Tipo == CAM_PERFIL_TIPO.Z_Purlin || (p.Tipo == CAM_PERFIL_TIPO.U_Dobrado && p.Aba > 0)) pts.Add(new Point(-bMs, aba));
                pts.Add(new Point(-bMs, 0));
                pts.Add(new Point(0, 0));
                pts.Add(new Point(0, H));
                pts.Add(new Point(bMi, H));
                if (p.Tipo == CAM_PERFIL_TIPO.Z_Purlin || (p.Tipo == CAM_PERFIL_TIPO.U_Dobrado && p.Aba > 0)) pts.Add(new Point(bMi, H - aba));
                DesenharPolilinhaSecao(canvas, pts, drawX, drawY, drawW, drawH, Math.Max(2.5, Math.Min(4.0, tw * 0.9)));
            }
            else if (p.Tipo == CAM_PERFIL_TIPO.T_Soldado)
            {
                double bT = Math.Max(bMs, 10.0);
                double tW = Math.Max(Math.Min(H, bT) * 0.07, tw);
                double tF = Math.Max(Math.Min(H, bT) * 0.08, tf);
                var pts = new List<Point>
                {
                    new Point(-bT * 0.5, 0), new Point(bT * 0.5, 0), new Point(bT * 0.5, tF),
                    new Point(tW * 0.5, tF), new Point(tW * 0.5, H), new Point(-tW * 0.5, H),
                    new Point(-tW * 0.5, tF), new Point(-bT * 0.5, tF)
                };
                DesenharPoligonoSecao(canvas, pts, drawX, drawY, drawW, drawH);
            }
            else
            {
                // I_Soldado, WLam, INP (suporta mesas assimetricas MS != MI)
                double bMax = Math.Max(bMs, bMi);
                double tW = Math.Max(Math.Min(H, bMax) * 0.06, tw);
                double tTop = Math.Max(Math.Min(H, bMax) * 0.07, tf);
                double tBot = Math.Max(Math.Min(H, bMax) * 0.07, tfi);
                var pts = new List<Point>
                {
                    new Point(-bMs * 0.5, 0), new Point(bMs * 0.5, 0), new Point(bMs * 0.5, tTop),
                    new Point(tW * 0.5, tTop), new Point(tW * 0.5, H - tBot),
                    new Point(bMi * 0.5, H - tBot), new Point(bMi * 0.5, H),
                    new Point(-bMi * 0.5, H), new Point(-bMi * 0.5, H - tBot),
                    new Point(-tW * 0.5, H - tBot), new Point(-tW * 0.5, tTop),
                    new Point(-bMs * 0.5, tTop)
                };
                DesenharPoligonoSecao(canvas, pts, drawX, drawY, drawW, drawH);
            }

            // Resumo compacto de dimensoes no rodape do card
            string dimTxt;
            if (p.Tipo == CAM_PERFIL_TIPO.Tubo_Redondo || p.Tipo == CAM_PERFIL_TIPO.Barra_Redonda)
                dimTxt = string.Format(CultureInfo.InvariantCulture, "Ø{0:0} x {1:0.##}", H, tw);
            else if (p.Tipo == CAM_PERFIL_TIPO.Chapa || p.Tipo == CAM_PERFIL_TIPO.Chapa_Xadrez || p.Tipo == CAM_PERFIL_TIPO.Barra_Chata)
                dimTxt = string.Format(CultureInfo.InvariantCulture, "{0:0} x {1:0.##}", H, tw);
            else
                dimTxt = string.Format(CultureInfo.InvariantCulture, "{0:0}x{1:0}x{2:0.##}", H, bMs, tw);

            AddText(canvas, dimTxt, x + 4, y + h - 14, 8.2, FontWeights.SemiBold, BrCotaTexto);
        }

        private static void DesenharSecaoPorDobras(Canvas canvas, Face liv1, double drawX, double drawY, double drawW, double drawH)
        {
            double corte = liv1.Largura > 0 ? liv1.Largura : 100.0;
            var dobras = liv1.Dobras
                .Select(d => new { PosY = Math.Abs(d.Linha.P1.Y), Angulo = d.Angulo })
                .Where(d => d.PosY > 0.5 && d.PosY < corte - 0.5)
                .OrderBy(d => d.PosY)
                .ToList();

            var pts = new List<Point> { new Point(0, 0) };
            double u = 0, v = 0, dirAng = 0, yAnt = 0;
            for (int i = 0; i <= dobras.Count; i++)
            {
                double yProx = i < dobras.Count ? dobras[i].PosY : corte;
                double len = Math.Max(yProx - yAnt, 1.0);
                u += Math.Cos(dirAng) * len;
                v += Math.Sin(dirAng) * len;
                pts.Add(new Point(u, v));
                yAnt = yProx;
                if (i < dobras.Count)
                {
                    double delta = dobras[i].Angulo - 180.0;
                    if (Math.Abs(delta) < 1.0) delta = 90.0;
                    dirAng += delta * Math.PI / 180.0;
                }
            }
            DesenharPolilinhaSecao(canvas, pts, drawX, drawY, drawW, drawH, 2.6);
        }

        private static void DesenharPoligonoSecao(Canvas canvas, List<Point> pts, double drawX, double drawY, double drawW, double drawH)
        {
            if (pts == null || pts.Count < 3) return;
            double minX = pts.Min(q => q.X), maxX = pts.Max(q => q.X);
            double minY = pts.Min(q => q.Y), maxY = pts.Max(q => q.Y);
            double sw = Math.Max(maxX - minX, 1.0);
            double sh = Math.Max(maxY - minY, 1.0);
            double esc = Math.Min(drawW / sw, drawH / sh) * 0.86;
            double offX = drawX + (drawW - sw * esc) * 0.5 - minX * esc;
            double offY = drawY + (drawH - sh * esc) * 0.5 - minY * esc;

            var pg = new Polygon { Fill = BrPecaFill, Stroke = BrPecaStroke, StrokeThickness = 1.5, StrokeLineJoin = PenLineJoin.Miter };
            for (int i = 0; i < pts.Count; i++)
                pg.Points.Add(new Point(offX + pts[i].X * esc, offY + pts[i].Y * esc));
            canvas.Children.Add(pg);
        }

        private static void DesenharPolilinhaSecao(Canvas canvas, List<Point> pts, double drawX, double drawY, double drawW, double drawH, double thick)
        {
            if (pts == null || pts.Count < 2) return;
            double minX = pts.Min(q => q.X), maxX = pts.Max(q => q.X);
            double minY = pts.Min(q => q.Y), maxY = pts.Max(q => q.Y);
            double sw = Math.Max(maxX - minX, 1.0);
            double sh = Math.Max(maxY - minY, 1.0);
            double esc = Math.Min(drawW / sw, drawH / sh) * 0.84;
            double offX = drawX + (drawW - sw * esc) * 0.5 - minX * esc;
            double offY = drawY + (drawH - sh * esc) * 0.5 - minY * esc;

            var pl = new Polyline { Stroke = BrPecaStroke, StrokeThickness = thick, StrokeLineJoin = PenLineJoin.Miter, StrokeStartLineCap = PenLineCap.Flat, StrokeEndLineCap = PenLineCap.Flat };
            for (int i = 0; i < pts.Count; i++)
                pl.Points.Add(new Point(offX + pts[i].X * esc, offY + pts[i].Y * esc));
            canvas.Children.Add(pl);
        }
        private static List<Point> DiscretizarLiv2D(IList<Liv> coords)
        {
            var pts = new List<Point>();
            if (coords == null || coords.Count < 2) return pts;

            int n = coords.Count;
            for (int i = 0; i < n; i++)
            {
                var p = coords[i];
                if (p.Raio > 0.05 && n >= 3)
                {
                    var pAnt = coords[(i - 1 + n) % n];
                    double cx = p.Origem.X;
                    double cy = p.Origem.Y;
                    double r = Math.Sqrt(Math.Pow(pAnt.Origem.X - cx, 2) + Math.Pow(pAnt.Origem.Y - cy, 2));
                    if (r < 0.05) r = p.Raio;

                    double ang1Rad = p.Ang1 * Math.PI / 180.0;
                    double sweepDeg = p.Ang2 - p.Ang1;
                    while (sweepDeg <= 1e-6) sweepDeg += 360.0;
                    if (sweepDeg > 360.0) sweepDeg -= 360.0;
                    double sweepRad = sweepDeg * Math.PI / 180.0;
                    double ang2Rad = ang1Rad + sweepRad;

                    double d1 = Math.Pow(cx + r * Math.Cos(ang1Rad) - pAnt.Origem.X, 2) + Math.Pow(cy + r * Math.Sin(ang1Rad) - pAnt.Origem.Y, 2);
                    double d2 = Math.Pow(cx + r * Math.Cos(ang2Rad) - pAnt.Origem.X, 2) + Math.Pow(cy + r * Math.Sin(ang2Rad) - pAnt.Origem.Y, 2);
                    bool reverso = d2 < d1;

                    int passos = Math.Max(12, (int)Math.Ceiling(sweepRad / (Math.PI / 16.0)));
                    for (int s = 1; s < passos; s++)
                    {
                        double t = (double)s / passos;
                        double ang = reverso ? (ang2Rad - sweepRad * t) : (ang1Rad + sweepRad * t);
                        pts.Add(new Point(cx + r * Math.Cos(ang), cy + r * Math.Sin(ang)));
                    }
                }
                else
                {
                    pts.Add(new Point(p.Origem.X, p.Origem.Y));
                }
            }

            var limpo = new List<Point>();
            for (int i = 0; i < pts.Count; i++)
            {
                var cur = pts[i];
                if (limpo.Count == 0 ||
                    Math.Abs(cur.X - limpo[limpo.Count - 1].X) > 0.05 ||
                    Math.Abs(cur.Y - limpo[limpo.Count - 1].Y) > 0.05)
                {
                    limpo.Add(cur);
                }
            }
            if (limpo.Count > 2 &&
                Math.Abs(limpo[0].X - limpo[limpo.Count - 1].X) <= 0.05 &&
                Math.Abs(limpo[0].Y - limpo[limpo.Count - 1].Y) <= 0.05)
            {
                limpo.RemoveAt(limpo.Count - 1);
            }
            return limpo;
        }

        private static void AddRect(Canvas c, double x, double y, double w, double h, Brush fill, Brush stroke, double thick, double radius)
        {
            var r = new Rectangle
            {
                Width = Math.Max(0, w),
                Height = Math.Max(0, h),
                Fill = fill,
                Stroke = stroke,
                StrokeThickness = thick,
                RadiusX = radius,
                RadiusY = radius
            };
            Canvas.SetLeft(r, x);
            Canvas.SetTop(r, y);
            c.Children.Add(r);
        }

        private static void AddLine(Canvas c, double x1, double y1, double x2, double y2, Brush stroke, double thick)
        {
            c.Children.Add(new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = stroke, StrokeThickness = thick });
        }

        private static void AddText(Canvas c, string texto, double x, double y, double size, FontWeight weight, Brush fg)
        {
            var tb = new TextBlock
            {
                Text = texto ?? "",
                FontSize = size,
                FontWeight = weight,
                Foreground = fg,
                TextAlignment = TextAlignment.Left
            };
            Canvas.SetLeft(tb, x);
            Canvas.SetTop(tb, y);
            c.Children.Add(tb);
        }
    }
}
