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

        private static SolidColorBrush Freeze(SolidColorBrush b) { b.Freeze(); return b; }

        public static void Desenhar(Canvas canvas, ReadCAM cam, bool mostrarCorte = false)
        {
            if (canvas == null) return;
            canvas.Children.Clear();
            canvas.Background = BrFundo;
            if (cam == null || cam.Formato == null || cam.Formato.Perfil == null) return;

            double w = canvas.ActualWidth > 80 ? canvas.ActualWidth : 900;
            double h = canvas.ActualHeight > 80 ? canvas.ActualHeight : 520;

            double margem = 8;
            double corpoY = margem;
            double corpoH = Math.Max(140, h - corpoY - margem);
            double areaVistasW = Math.Max(260, w - margem * 2);
            double corteW = 114;
            double corteH = 102;
            double painelDirX = margem + areaVistasW - corteW - 6;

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
                    DesenharFace(canvas, cam, fv.Item2, fv.Item1, margem + 6, curY, areaVistasW - 12, fh, compRef, soldasTodas, fv.Item4);
                    curY += fh + gap;
                }
            }

            if (mostrarCorte) DesenharPainelDireito(canvas, cam, painelDirX, corpoY + 6, corteW, corteH, soldasTodas);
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
            List<Tuple<string, Solda>> soldasTodas, bool ehVistaSuperior = false)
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

            string info = string.Format(CultureInfo.InvariantCulture, "{0}  ({1:0.#} x {2:0.#} mm | {3} furos{4})",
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
                        ? string.Format(CultureInfo.InvariantCulture, "Ø{0:0.#}", recW)
                        : string.Format(CultureInfo.InvariantCulture, "{0:0.#}x{1:0.#}", recW, recH);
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
                    AddText(canvas, string.Format(CultureInfo.InvariantCulture, "Dobra Y={0:0.#} ({1:0.#}°)", Math.Abs(yRaw), dob.Angulo),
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

            if (face.Furacoes != null && face.Furacoes.Count > 0)
            {
                var gruposX = new List<double>();
                foreach (var fr in face.Furacoes)
                {
                    double fx = mapX(fr.Origem.X);
                    double fyVal = fr.Origem.Y;
                    if (maxY <= 0.5 && minY < -0.5 && fyVal > 0.5) fyVal = -fyVal;
                    else if (minY >= -0.5 && maxY > 0.5 && fyVal < -0.5) fyVal = -fyVal;
                    double fy = mapY(fyVal);
                    double rPx = Math.Max(3.2, Math.Min(9.0, (fr.Diametro * 0.5) * Math.Min(sx, sy)));

                    if (fr.Oblongo > 0.5)
                    {
                        double wObl = Math.Max(rPx * 2 + 4, (fr.Diametro + fr.Oblongo) * sx);
                        double hObl = rPx * 2;
                        var rect = new Rectangle
                        {
                            Width = wObl, Height = hObl, RadiusX = rPx, RadiusY = rPx,
                            Fill = BrFuroFill, Stroke = BrFuro, StrokeThickness = 1.4,
                            RenderTransformOrigin = new Point(0.5, 0.5),
                            RenderTransform = new RotateTransform(ehVistaSuperior ? fr.Angulo : -fr.Angulo)
                        };
                        Canvas.SetLeft(rect, fx - wObl * 0.5);
                        Canvas.SetTop(rect, fy - hObl * 0.5);
                        canvas.Children.Add(rect);
                    }
                    else
                    {
                        var el = new Ellipse { Width = rPx * 2, Height = rPx * 2, Fill = BrFuroFill, Stroke = BrFuro, StrokeThickness = 1.4 };
                        Canvas.SetLeft(el, fx - rPx);
                        Canvas.SetTop(el, fy - rPx);
                        canvas.Children.Add(el);
                    }

                    AddLine(canvas, fx - rPx - 2, fy, fx + rPx + 2, fy, BrFuro, 0.7);
                    AddLine(canvas, fx, fy - rPx - 2, fx, fy + rPx + 2, BrFuro, 0.7);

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
            AddText(canvas, comp.ToString("0.#", CultureInfo.InvariantCulture), dx + dw * 0.5 - 14, cotaBotY - 11, 8.5, FontWeights.SemiBold, BrCotaTexto);

            double cotaDirX = dx + dw + 10;
            AddLine(canvas, cotaDirX, dy, cotaDirX, dy + dh, BrCotaLinha, 0.8);
            AddLine(canvas, cotaDirX - 3, dy, cotaDirX + 3, dy, BrCotaLinha, 0.8);
            AddLine(canvas, cotaDirX - 3, dy + dh, cotaDirX + 3, dy + dh, BrCotaLinha, 0.8);
            AddText(canvas, larg.ToString("0.#", CultureInfo.InvariantCulture), cotaDirX + 4, dy + dh * 0.5 - 6, 8.5, FontWeights.SemiBold, BrCotaTexto);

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

        private static void DesenharPainelDireito(
            Canvas canvas,
            ReadCAM cam,
            double x,
            double y,
            double w,
            double h,
            List<Tuple<string, Solda>> soldasTodas, bool ehVistaSuperior = false)
        {
            // Card flutuante compacto no canto superior direito (sem roubar largura das vistas)
            var bgCard = Freeze(new SolidColorBrush(Color.FromArgb(230, 15, 23, 42)));
            AddRect(canvas, x, y, w, h, bgCard, BrBorda, 1, 5);
            AddText(canvas, "CORTE", x + 6, y + 3, 8.0, FontWeights.Bold, BrTextoSuave);
            DesenharSecaoTransversal(canvas, cam, x + 4, y + 15, w - 8, h - 18);

            if (soldasTodas != null && soldasTodas.Count > 0)
            {
                int maxExibir = Math.Min(soldasTodas.Count, 3);
                double sy = y + h + 5;
                double sh = 18 + maxExibir * 14;
                AddRect(canvas, x, sy, w, sh, bgCard, BrBorda, 1, 5);
                AddText(canvas, "SOLDAS", x + 6, sy + 2, 7.8, FontWeights.Bold, BrSolda);
                for (int i = 0; i < maxExibir; i++)
                {
                    var item = soldasTodas[i];
                    var s = item.Item2;
                    AddText(canvas, string.Format(CultureInfo.InvariantCulture, "{0}: {1} T={2:0.#}", item.Item1, s.Tipo, s.T),
                        x + 6, sy + 15 + i * 13, 7.8, FontWeights.Normal, BrCotaTexto);
                }
            }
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
                if (p.Tipo == CAM_PERFIL_TIPO.Z_Purlin) pts.Add(new Point(-bMs, aba));
                pts.Add(new Point(-bMs, 0));
                pts.Add(new Point(0, 0));
                pts.Add(new Point(0, H));
                pts.Add(new Point(bMi, H));
                if (p.Tipo == CAM_PERFIL_TIPO.Z_Purlin) pts.Add(new Point(bMi, H - aba));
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
                dimTxt = string.Format(CultureInfo.InvariantCulture, "Ø{0:0.#} x {1:0.##}", H, tw);
            else if (p.Tipo == CAM_PERFIL_TIPO.Chapa || p.Tipo == CAM_PERFIL_TIPO.Chapa_Xadrez || p.Tipo == CAM_PERFIL_TIPO.Barra_Chata)
                dimTxt = string.Format(CultureInfo.InvariantCulture, "{0:0.#} x {1:0.##}", H, tw);
            else
                dimTxt = string.Format(CultureInfo.InvariantCulture, "{0:0.#}x{1:0.#}x{2:0.##}", H, bMs, tw);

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
