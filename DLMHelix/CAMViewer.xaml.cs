using Conexoes;
using Conexoes.WPF;
using DLM.cam;
using DLM.desenho;
using DLM.IFCEngine;
using DLM.TecnoMetalDecoder;
using DLM.vars;
using HelixToolkit.Wpf;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;

namespace DLM.helix
{
    public partial class CAMViewer : UserControl
    {
        private bool _preferirAba2D;
        public bool Aba2DSelecionada => this.grid_vista_2d != null && this.grid_vista_2d.Visibility == Visibility.Visible;

        public void SelecionarAba2D(bool selecionar2D)
        {
            _preferirAba2D = selecionar2D;
            if (this.grid_vista_2d == null || this.grid_vista_3d == null) return;
            if (this.grid_vista_info != null) this.grid_vista_info.Visibility = Visibility.Collapsed;
            if (selecionar2D && _suporta2DAtual)
            {
                this.grid_vista_3d.Visibility = Visibility.Collapsed;
                this.grid_vista_2d.Visibility = Visibility.Visible;
                if (this.MVC != null && this.MVC.CAM != null &&
                    grid_cam_2d_visual != null && grid_cam_2d_visual.Visibility == Visibility.Visible)
                {
                    var camAtual = this.MVC.CAM;
                    Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
                    {
                        if (this.grid_vista_2d != null && this.grid_vista_2d.Visibility == Visibility.Visible &&
                            ReferenceEquals(this.MVC?.CAM, camAtual) && canvas_cam_2d != null)
                        {
                            RedesenharCam2DAtual();
                
                        }
                    }));
                }
            }
            else if (!selecionar2D && _suporta3DAtual)
            {
                this.grid_vista_2d.Visibility = Visibility.Collapsed;
                this.grid_vista_3d.Visibility = Visibility.Visible;
            }
            AtualizarBotoesModo();
        }

        private void AplicarAbaPreferida(bool suporta3D, bool suporta2D)
        {
            _suporta3DAtual = suporta3D;
            _suporta2DAtual = suporta2D;
            if (this.grid_vista_3d == null || this.grid_vista_2d == null) return;

            bool mostrar2D = _somente2D ? suporta2D : ((suporta3D && suporta2D) ? _preferirAba2D : suporta2D);
            if (this.grid_vista_info != null) this.grid_vista_info.Visibility = Visibility.Collapsed;
            this.grid_vista_3d.Visibility = !mostrar2D && suporta3D ? Visibility.Visible : Visibility.Collapsed;
            this.grid_vista_2d.Visibility = mostrar2D && suporta2D ? Visibility.Visible : Visibility.Collapsed;
            AtualizarBotoesModo();
        }

        private bool _suporta3DAtual = true;
        private bool _suporta2DAtual = true;
        private bool _somente2D = false;
        private static bool _mostrarColunaDetalhes2D = false;

        private class NotaCam2DItem
        {
            public int Indice { get; set; }
            public string Texto { get; set; }
            public Brush Fundo { get; set; }
        }

        public bool ModoInteracaoFuros { get; set; } = false;
        public event Action<FaceNum, int, bool> FuroClicado;
        private readonly List<CAMDesenho2DCanvas.FuroHit2D> _hitsFuros2D = new List<CAMDesenho2DCanvas.FuroHit2D>();
        private FaceNum? _faceDestacada2D = null;
        private HashSet<int> _indicesFurosDestacados2D = null;

        public bool ModoInteracaoArestas { get; set; } = false;
        public event Action<int> ArestaClicada;
        private readonly List<CAMDesenho2DCanvas.ArestaHit2D> _hitsArestas2D = new List<CAMDesenho2DCanvas.ArestaHit2D>();
        private readonly List<CAMDesenho2DCanvas.VerticeHit2D> _hitsVertices2D = new List<CAMDesenho2DCanvas.VerticeHit2D>();
        private bool _mostrarArestasVertices2D = false;
        private int? _arestaDestacada2D = null;

        public bool ModoInteracaoPontoX { get; set; } = false;
        public event Action<double> PontoXClicado;
        private readonly List<CAMDesenho2DCanvas.FaceArea2D> _areasFaces2D = new List<CAMDesenho2DCanvas.FaceArea2D>();
        private double? _linhaXDestacada2D = null;

        public bool ModoInteracaoNotas { get; set; } = false;
        public event Action<int> NotaClicada;
        private int? _notaDestacada2D = null;

        public void DefinirSomente2D(bool somente2D)
        {
            _somente2D = somente2D;
            if (somente2D)
            {
                Set2D();
            }
            AtualizarBotoesModo();
        }

        public void DestacarFuros2D(FaceNum? face, IEnumerable<int> indices)
        {
            _faceDestacada2D = face;
            _indicesFurosDestacados2D = indices != null ? new HashSet<int>(indices) : null;
            RedesenharCam2DAtual();
        }

        public void DestacarAresta2D(int? indiceAresta, bool mostrarArestasVertices)
        {
            _arestaDestacada2D = indiceAresta;
            _mostrarArestasVertices2D = mostrarArestasVertices;
            RedesenharCam2DAtual();
        }

        public void DestacarLinhaX2D(double? xMm)
        {
            _linhaXDestacada2D = xMm;
            RedesenharCam2DAtual();
        }

        public void DestacarNota2D(int? indiceNota)
        {
            _notaDestacada2D = indiceNota;
            AtualizarNotasCam2D(this.MVC?.CAM);
        }

        private void RedesenharCam2DAtual()
        {
            var camAtual = this.MVC?.CAM;
            if (camAtual != null && canvas_cam_2d != null)
            {
                CAMDesenho2DCanvas.Desenhar(
                    canvas_cam_2d, camAtual, _mostrarColunaDetalhes2D,
                    _faceDestacada2D, _indicesFurosDestacados2D, _hitsFuros2D,
                    _mostrarArestasVertices2D, _arestaDestacada2D, _hitsArestas2D, _hitsVertices2D,
                    _linhaXDestacada2D, _areasFaces2D);
                AtualizarNotasCam2D(camAtual);
            }
        }

        private void AtualizarNotasCam2D(ReadCAM cam)
        {
            if (bd_notas_cam_2d == null || lst_notas_cam_2d == null) return;
            var notas = new List<NotaCam2DItem>();
            if (cam != null && cam.Notas != null)
            {
                for (int i = 0; i < cam.Notas.Count; i++)
                {
                    var n = cam.Notas[i];
                    string msg = (n != null ? n.Mensagem : null)?.Trim();
                    if (!string.IsNullOrEmpty(msg))
                    {
                        bool dest = _notaDestacada2D.HasValue && _notaDestacada2D.Value == i;
                        notas.Add(new NotaCam2DItem
                        {
                            Indice = i,
                            Texto = "• " + msg,
                            Fundo = dest ? new SolidColorBrush(Color.FromRgb(253, 224, 71)) : Brushes.Transparent
                        });
                    }
                }
            }
            lst_notas_cam_2d.ItemsSource = notas;
            bd_notas_cam_2d.Visibility = notas.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void nota_cam_2d_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!ModoInteracaoNotas) return;
            var fe = sender as FrameworkElement;
            var item = fe != null ? fe.DataContext as NotaCam2DItem : null;
            if (item == null) return;
            NotaClicada?.Invoke(item.Indice);
            e.Handled = true;
        }

        private static double DistanciaPontoSegmento(Point p, double x1, double y1, double x2, double y2)
        {
            double dx = x2 - x1;
            double dy = y2 - y1;
            double len2 = dx * dx + dy * dy;
            if (len2 < 1e-6) return Math.Sqrt((p.X - x1) * (p.X - x1) + (p.Y - y1) * (p.Y - y1));
            double t = ((p.X - x1) * dx + (p.Y - y1) * dy) / len2;
            if (t < 0) t = 0;
            else if (t > 1) t = 1;
            double px = x1 + t * dx;
            double py = y1 + t * dy;
            return Math.Sqrt((p.X - px) * (p.X - px) + (p.Y - py) * (p.Y - py));
        }

        private void canvas_cam_2d_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (canvas_cam_2d == null) return;
            Point pt = e.GetPosition(canvas_cam_2d);

            if (ModoInteracaoFuros && _hitsFuros2D.Count > 0)
            {
                CAMDesenho2DCanvas.FuroHit2D melhor = null;
                double melhorDist = double.MaxValue;
                foreach (var h in _hitsFuros2D)
                {
                    double dx = pt.X - h.Cx;
                    double dy = pt.Y - h.Cy;
                    double d = Math.Sqrt(dx * dx + dy * dy);
                    double tol = Math.Max(h.RaioPx + 9.0, 14.0);
                    if (d <= tol && d < melhorDist)
                    {
                        melhorDist = d;
                        melhor = h;
                    }
                }
                if (melhor != null)
                {
                    bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
                    FuroClicado?.Invoke(melhor.Face, melhor.Indice, ctrl);
                    e.Handled = true;
                    return;
                }
            }

            if (ModoInteracaoArestas && (_hitsVertices2D.Count > 0 || _hitsArestas2D.Count > 0))
            {
                // 1) Clique direto em vértice (V1, V2, ...) seleciona a aresta correspondente
                CAMDesenho2DCanvas.VerticeHit2D melhorV = null;
                double melhorDistV = double.MaxValue;
                foreach (var v in _hitsVertices2D)
                {
                    double dx = pt.X - v.Cx;
                    double dy = pt.Y - v.Cy;
                    double d = Math.Sqrt(dx * dx + dy * dy);
                    if (d <= 16.0 && d < melhorDistV)
                    {
                        melhorDistV = d;
                        melhorV = v;
                    }
                }
                if (melhorV != null)
                {
                    ArestaClicada?.Invoke(melhorV.Indice);
                    e.Handled = true;
                    return;
                }

                // 2) Clique em cima da aresta (A1, A2, ...)
                CAMDesenho2DCanvas.ArestaHit2D melhorA = null;
                double melhorDistA = double.MaxValue;
                foreach (var a in _hitsArestas2D)
                {
                    double d = DistanciaPontoSegmento(pt, a.X1, a.Y1, a.X2, a.Y2);
                    if (d <= 14.0 && d < melhorDistA)
                    {
                        melhorDistA = d;
                        melhorA = a;
                    }
                }
                if (melhorA != null)
                {
                    ArestaClicada?.Invoke(melhorA.Indice);
                    e.Handled = true;
                    return;
                }
            }

            if (ModoInteracaoPontoX && _areasFaces2D.Count > 0)
            {
                var area = _areasFaces2D.FirstOrDefault(a => a.Face == FaceNum.LIV1) ?? _areasFaces2D[0];
                if (area != null && area.Sx > 1e-6 &&
                    pt.X >= area.Dx - 20 && pt.X <= area.Dx + area.Dw + 20 &&
                    pt.Y >= area.Dy - 25 && pt.Y <= area.Dy + area.Dh + 25)
                {
                    double xMm = (pt.X - area.Dx) / area.Sx;
                    if (xMm < 0) xMm = 0;
                    if (xMm > area.Comp) xMm = area.Comp;
                    PontoXClicado?.Invoke(Math.Round(xMm, 1));
                    e.Handled = true;
                    return;
                }
            }
        }

        private void AtualizarBotoesModo()
        {
            bool em3D = this.grid_vista_3d != null && this.grid_vista_3d.Visibility == Visibility.Visible;
            bool em2D = this.grid_vista_2d != null && this.grid_vista_2d.Visibility == Visibility.Visible;
            bool em2DHelix = em2D && this.grid_dxf_2d_helix != null && this.grid_dxf_2d_helix.Visibility == Visibility.Visible;

            if (bt_modo_3d != null)
            {
                bt_modo_3d.Visibility = (_suporta3DAtual && !_somente2D) ? Visibility.Visible : Visibility.Collapsed;
                bt_modo_3d.IsChecked = em3D;
            }
            if (bt_modo_2d != null)
            {
                bt_modo_2d.Visibility = _suporta2DAtual ? Visibility.Visible : Visibility.Collapsed;
                bt_modo_2d.IsChecked = em2D;
            }
            if (bt_modo_info != null)
            {
                bt_modo_info.Visibility = (_suporta3DAtual || _suporta2DAtual) ? Visibility.Visible : Visibility.Collapsed;
                bt_modo_info.IsChecked = this.grid_vista_info != null && this.grid_vista_info.Visibility == Visibility.Visible;
            }
            if (bd_seletor_modo != null)
            {
                bd_seletor_modo.Visibility = (_suporta3DAtual || _suporta2DAtual) ? Visibility.Visible : Visibility.Collapsed;
            }
            if (grp_ferramentas_3d != null)
            {
                grp_ferramentas_3d.Visibility = em3D ? Visibility.Visible : Visibility.Collapsed;
                if (!em3D && bt_ferramentas_3d != null) bt_ferramentas_3d.IsChecked = false;
            }
            if (grp_ferramentas_2d != null)
            {
                grp_ferramentas_2d.Visibility = em2DHelix ? Visibility.Visible : Visibility.Collapsed;
                if (!em2DHelix && bt_ferramentas_2d != null) bt_ferramentas_2d.IsChecked = false;
            }
        }

        private void bt_modo_3d_Click(object sender, RoutedEventArgs e)
        {
            if (!_suporta3DAtual || _somente2D) return;
            if (this.grid_vista_info != null) this.grid_vista_info.Visibility = Visibility.Collapsed;
            SelecionarAba2D(false);
        }

        private void bt_modo_2d_Click(object sender, RoutedEventArgs e)
        {
            if (!_suporta2DAtual) return;
            if (this.grid_vista_info != null) this.grid_vista_info.Visibility = Visibility.Collapsed;
            SelecionarAba2D(true);
        }

        private void bt_modo_info_Click(object sender, RoutedEventArgs e)
        {
            if (this.grid_vista_info == null) return;
            if (this.grid_vista_3d != null) this.grid_vista_3d.Visibility = Visibility.Collapsed;
            if (this.grid_vista_2d != null) this.grid_vista_2d.Visibility = Visibility.Collapsed;
            this.grid_vista_info.Visibility = Visibility.Visible;
            PopularTabelaInfo();
            AtualizarBotoesModo();
        }

                private void PopularTabelaInfo()
        {
            if (this.dg_info_arquivo == null) return;
            var linhas = new List<Tuple<string, string>>();
            Action<string, object> add = (k, v) =>
            {
                string s = v == null ? "" : v.ToString().Trim();
                if (!string.IsNullOrEmpty(s)) linhas.Add(Tuple.Create(k, s));
            };

            var cam = this.MVC?.CAM;
            if (cam != null)
            {
                var h = cam.GetCam()?.Cabecalho;
                var p = cam.Formato?.Perfil;
                add("Nome / Posição", cam.Nome);
                add("Arquivo", cam.Arquivo);
                add("Descrição", cam.Descricao);
                if (p != null)
                {
                    add("Perfil (Tipo)", p.Tipo);
                    add("Família", p.Familia);
                    if (p.Altura > 0) add("Altura (mm)", p.Altura.ToString("0.##"));
                    if (p.Largura > 0) add("Largura (mm)", p.Largura.ToString("0.##"));
                    if (p.Esp > 0) add("Espessura / Alma (mm)", p.Esp.ToString("0.##"));
                    if (p.Largura_MS > 0) add("Mesa Superior (mm)", p.Largura_MS.ToString("0.##") + " x " + p.Esp_MS.ToString("0.##"));
                    if (p.Largura_MI > 0) add("Mesa Inferior (mm)", p.Largura_MI.ToString("0.##") + " x " + p.Esp_MI.ToString("0.##"));
                }
                if (cam.Comprimento > 0) add("Comprimento (mm)", cam.Comprimento.ToString("0.##"));
                if (cam.Largura > 0) add("Largura / Corte (mm)", cam.Largura.ToString("0.##"));
                if (cam.Espessura > 0) add("Espessura (mm)", cam.Espessura.ToString("0.##"));
                add("Material", cam.Material);
                if (cam.Peso > 0) add("Peso Unitário (kg)", cam.Peso.ToString("0.###"));
                if (h != null)
                {
                    if (h.Quantidade > 0) add("Quantidade", h.Quantidade.ToString());
                    if (!string.IsNullOrWhiteSpace(h.SUN_LIS) && h.SUN_LIS != "0") add("Superfície (m²)", h.SUN_LIS);
                    add("Marca", h.Marca);
                    add("Tratamento / Ficha", h.Tratamento);
                    add("Prancha", h.Prancha);
                    add("Obra", h.Obra);
                    add("Pedido", h.Pedido);
                    add("Etapa", h.Etapa);
                    add("Cliente", h.Cliente);
                    add("Revisão", h.Revisao);
                    add("Data", h.Data);
                    add("Software", h.Versao_Software);
                    add("Observações", h.Nota_Principal);
                }
                if (cam.Formato != null)
                {
                    int f1 = cam.Formato.LIV1?.Furacoes?.Count ?? 0;
                    int f2 = cam.Formato.LIV2?.Furacoes?.Count ?? 0;
                    int f3 = cam.Formato.LIV3?.Furacoes?.Count ?? 0;
                    int dob = cam.Formato.LIV1?.Dobras?.Count ?? 0;
                    int rec = (cam.Formato.LIV1?.RecortesInternos?.Count ?? 0) + (cam.Formato.LIV2?.RecortesInternos?.Count ?? 0) + (cam.Formato.LIV3?.RecortesInternos?.Count ?? 0);
                    int sld = (cam.Formato.LIV1?.Soldas?.Count(s => s != null && s.Tipo != TAB_CAM_TIPO_SOLDA._) ?? 0)
                            + (cam.Formato.LIV2?.Soldas?.Count(s => s != null && s.Tipo != TAB_CAM_TIPO_SOLDA._) ?? 0)
                            + (cam.Formato.LIV3?.Soldas?.Count(s => s != null && s.Tipo != TAB_CAM_TIPO_SOLDA._) ?? 0);
                    add("Furos (LIV1 / LIV2 / LIV3)", f1 + " / " + f2 + " / " + f3);
                    if (dob > 0) add("Dobras", dob);
                    if (rec > 0) add("Recortes Internos", rec);
                    if (sld > 0) add("Soldas", sld);
                }
            }
            else if (!string.IsNullOrWhiteSpace(this.ArquivoCarregado))
            {
                add("Arquivo", Path.GetFileName(this.ArquivoCarregado));
                add("Caminho", this.ArquivoCarregado);
                if (File.Exists(this.ArquivoCarregado))
                {
                    var fi = new FileInfo(this.ArquivoCarregado);
                    add("Tamanho", fi.Length >= 1048576 ? (fi.Length / 1048576.0).ToString("0.##") + " MB" : (fi.Length / 1024.0).ToString("0.#") + " KB");
                    add("Última Modificação", fi.LastWriteTime.ToString("dd/MM/yyyy HH:mm:ss"));
                }
                if (_modeloIfcAtual != null)
                {
                    add("Elementos 3D", _modeloIfcAtual.Elementos.Count(e => e != null && !e.EhAbertura));
                    add("Triângulos", _modeloIfcAtual.Elementos.Where(e => e != null && !e.EhAbertura).Sum(e => e.Triangulos.Count));
                }
                if (this.DxfCarregado != null)
                {
                    add("Layers DXF", this.DxfCarregado.Layers.Count);
                    add("Layouts DXF", this.DxfCarregado.Layouts.Count);
                }
            }

            this.dg_info_arquivo.ItemsSource = linhas;
        }
        public HelixViewport3D View2D => this.viewPort2D;
        public HelixViewport3D View3D => this.viewPort3D;

        // ==========================================
        // CONTROLE DE ZOOM
        // ==========================================
        /// <summary>
        /// Quantas vezes (passos de scroll) o usu?rio pode aproximar (Zoom In) a partir da base.
        /// </summary>
        /// <summary>
        /// Escala de distanciamento para tipos de linha no Helix (DashDot, Hidden, Dashed, etc.). Padrao: 50.0.
        /// </summary>
        public double LineTypeScale
        {
            get => Render2d.LineTypeScale;
            set => Render2d.LineTypeScale = value;
        }

        private string _arquivoCarregado;
        public string ArquivoCarregado
        {
            get => _arquivoCarregado;
            private set
            {
                _arquivoCarregado = value;
                AtualizarBotaoAbrirExterno();
            }
        }
        public netDxf.DxfDocument DxfCarregado { get; private set; }

        public int PassosZoomIn { get; set; } = 45;
        public double FatorAproximacao { get; set; } = 0.5;

        /// <summary>
        /// Quantas vezes (passos de scroll) o usu?rio pode afastar (Zoom Out) a partir da base.
        /// </summary>
        public int PassosZoomOut { get; set; } = 15;

        /// <summary>
        /// Quando verdadeiro, o zoom ? animado (interpolado a cada frame) em vez de saltar de uma vez.
        /// </summary>
        public bool ZoomSuave { get; set; } = true;

        /// <summary>
        /// Quando verdadeiro, o zoom aproxima/afasta em dire??o ao ponteiro do mouse
        /// (o ponto sob o mouse permanece fixo). Falso mant?m o zoom centrado na tela.
        /// </summary>
        public bool ZoomNoCursor { get; set; } = true;

        // Fator aplicado por passo de scroll (120 unidades de Delta)
        private const double FATOR_ZOOM = 1.08;

        // Constante de tempo da suaviza??o do zoom, em segundos. Menor = mais responsivo.
        private const double TAU_ZOOM = 0.06;
        // ==========================================

        // ==========================================
        // IN?RCIA DA C?MERA (PAN)
        // ==========================================
        private double _inercia = 0.80;

        /// <summary>
        /// Fator de in?rcia da c?mera. A in?rcia padr?o do Helix (0.93) d? sensa??o de arrasto.
        /// Valores menores deixam o pan mais "colado" ao mouse. 0 desativa a in?rcia.
        /// </summary>
        public double InerciaCamera
        {
            get { return _inercia; }
            set
            {
                _inercia = Math.Max(0, Math.Min(0.99, value));
                ConfigurarNavegacao(this.viewPort2D);
            this.viewPort2D.IsRotationEnabled = false;
            this.viewPort2D.RotateGesture = null;
            this.viewPort2D.RotateGesture2 = null;
                ConfigurarNavegacao(this.viewPort3D);
            }
        }

        private void ConfigurarNavegacao(HelixViewport3D vp)
        {
            if (vp == null) return;
            vp.IsInertiaEnabled = _inercia > 0;
            if (_inercia > 0) vp.CameraInertiaFactor = _inercia;
        }
        // ==========================================

        // ==========================================
        // LIMITE DE PAN
        // ==========================================
        private double _fracaoVisivelMinima = 0.25;

        /// <summary>
        /// Fra??o m?nima da largura/altura da vista que deve continuar coberta pelos objetos.
        /// 0.25 = o usu?rio nunca consegue arrastar at? sobrar menos de 25% da tela com objeto.
        /// Use 0 para desativar o limite.
        /// </summary>
        public double FracaoVisivelMinima
        {
            get { return _fracaoVisivelMinima; }
            set
            {
                _fracaoVisivelMinima = value;
                _est2D.CacheValido = false;
                _est3D.CacheValido = false;
            }
        }
        // ==========================================

        /// <summary>
        /// Estado por viewport: base de zoom, zoom alvo da anima??o, limites dos objetos
        /// e cache do ?ltimo estado da c?mera (para evitar recalcular o limite quando nada mudou).
        /// </summary>
        private class EstadoViewport
        {
            public double LarguraBase = 1.0;
            public double LarguraAlvo = double.NaN;
            public Point CursorZoom;
            public Rect3D Bounds = Rect3D.Empty;

            public bool CacheValido;
            private Point3D _pos;
            private Vector3D _look;
            private Vector3D _up;
            private double _width;
            private double _w;
            private double _h;

            public bool Animando { get { return !double.IsNaN(LarguraAlvo); } }

            public bool CacheIgual(OrthographicCamera cam, HelixViewport3D vp)
            {
                return CacheValido
                    && cam.Position == _pos
                    && cam.LookDirection == _look
                    && cam.UpDirection == _up
                    && cam.Width == _width
                    && vp.ActualWidth == _w
                    && vp.ActualHeight == _h;
            }

            public void Salvar(OrthographicCamera cam, HelixViewport3D vp)
            {
                _pos = cam.Position;
                _look = cam.LookDirection;
                _up = cam.UpDirection;
                _width = cam.Width;
                _w = vp.ActualWidth;
                _h = vp.ActualHeight;
                CacheValido = true;
            }

            public void Resetar()
            {
                LarguraAlvo = double.NaN;
                CacheValido = false;
            }
        }

        private readonly EstadoViewport _est2D = new EstadoViewport();
        private readonly EstadoViewport _est3D = new EstadoViewport();

        private bool _isInitializedZoom = false;
        private bool _boundsSujos = true;
        private bool _zoomPendente = false;
        private bool _renderingAtivo = false;

        private readonly Stopwatch _cronometro = Stopwatch.StartNew();
        private double _ultimoTick = 0;

        /// <summary>
        /// Procura uma linha pr?xima ao ponto no View2D.
        /// Com c?mera ortogr?fica, calcula diretamente a dist?ncia ponto-segmento em 2D usando Bounds
        /// para filtrar rapidamente, evitando centenas de chamadas custosas ao VisualTreeHelper.HitTest.
        /// </summary>
        public LinhaVisual3D GetLinhaSelecao(Point center, int radius = 10, int step = 1)
        {
            var vp = this.View2D;
            if (vp != null && vp.ActualWidth > 0 && vp.ActualHeight > 0)
            {
                var orthoCam = vp.Camera as OrthographicCamera;
                if (orthoCam != null && orthoCam.Width > 0 && ObterEixosTela(orthoCam, out Vector3D right, out Vector3D up))
                {
                    double unidadesPorPixel = orthoCam.Width / vp.ActualWidth;
                    double cx = center.X - (vp.ActualWidth * 0.5);
                    double cy = center.Y - (vp.ActualHeight * 0.5);

                    Point3D cursorMundo = orthoCam.Position + (right * (cx * unidadesPorPixel)) - (up * (cy * unidadesPorPixel));

                    bool vistaTopPadrao = Math.Abs(right.X - 1.0) < 1e-6 && Math.Abs(up.Y - 1.0) < 1e-6;
                    double cursorX = vistaTopPadrao ? cursorMundo.X : (right.X * cursorMundo.X + right.Y * cursorMundo.Y + right.Z * cursorMundo.Z);
                    double cursorY = vistaTopPadrao ? cursorMundo.Y : (up.X * cursorMundo.X + up.Y * cursorMundo.Y + up.Z * cursorMundo.Z);

                    double raioMundoBase = Math.Max(radius, 1) * unidadesPorPixel;
                    double tolEmpateQuad = (1.5 * unidadesPorPixel) * (1.5 * unidadesPorPixel);

                    LinhaVisual3D melhorLinha = null;
                    double melhorDistQuad = double.MaxValue;
                    double melhorTamanhoBounds = double.MaxValue;

                    var children = vp.Children;
                    int count = children.Count;
                    for (int i = 0; i < count; i++)
                    {
                        var linha = children[i] as LinhaVisual3D;
                        if (linha == null) continue;

                        var pts = linha.Points;
                        if (pts == null || pts.Count < 2) continue;

                        double margemExtra = (linha.Thickness * 0.5) * unidadesPorPixel;
                        double limiteMundo = raioMundoBase + margemExtra;
                        double limiteQuad = limiteMundo * limiteMundo;

                        Rect3D b = linha.Bounds;
                        double tamBounds = b.IsEmpty ? double.MaxValue : (b.SizeX + b.SizeY);

                        if (vistaTopPadrao)
                        {
                            if (!b.IsEmpty)
                            {
                                if (cursorX < b.X - limiteMundo || cursorX > b.X + b.SizeX + limiteMundo ||
                                    cursorY < b.Y - limiteMundo || cursorY > b.Y + b.SizeY + limiteMundo)
                                {
                                    continue;
                                }
                            }

                            int ptCount = pts.Count;
                            for (int j = 0; j + 1 < ptCount; j += 2)
                            {
                                Point3D p1 = pts[j];
                                Point3D p2 = pts[j + 1];
                                double dQuad = DistanciaPontoSegmentoQuad2D(cursorX, cursorY, p1.X, p1.Y, p2.X, p2.Y);
                                if (dQuad <= limiteQuad)
                                {
                                    bool maisPerto = dQuad < melhorDistQuad;
                                    if (melhorLinha != null && dQuad <= tolEmpateQuad && melhorDistQuad <= tolEmpateQuad)
                                    {
                                        maisPerto = tamBounds <= melhorTamanhoBounds;
                                    }

                                    if (maisPerto)
                                    {
                                        melhorDistQuad = dQuad;
                                        melhorLinha = linha;
                                        melhorTamanhoBounds = tamBounds;
                                    }
                                }
                            }
                        }
                        else
                        {
                            int ptCount = pts.Count;
                            for (int j = 0; j + 1 < ptCount; j += 2)
                            {
                                Point3D p1 = pts[j];
                                Point3D p2 = pts[j + 1];
                                double x1 = right.X * p1.X + right.Y * p1.Y + right.Z * p1.Z;
                                double y1 = up.X * p1.X + up.Y * p1.Y + up.Z * p1.Z;
                                double x2 = right.X * p2.X + right.Y * p2.Y + right.Z * p2.Z;
                                double y2 = up.X * p2.X + up.Y * p2.Y + up.Z * p2.Z;

                                double dQuad = DistanciaPontoSegmentoQuad2D(cursorX, cursorY, x1, y1, x2, y2);
                                if (dQuad <= limiteQuad && dQuad <= melhorDistQuad)
                                {
                                    melhorDistQuad = dQuad;
                                    melhorLinha = linha;
                                    melhorTamanhoBounds = tamBounds;
                                }
                            }
                        }
                    }

                    return melhorLinha;
                }
            }

            if (step < 1) step = 1;

            var hit = TestarLinha(center);
            if (hit != null) return hit;

            for (int r = step; r <= radius; r += step)
            {
                // Linhas superior e inferior do anel
                for (int d = -r; d <= r; d += step)
                {
                    hit = TestarLinha(new Point(center.X + d, center.Y - r));
                    if (hit != null) return hit;

                    hit = TestarLinha(new Point(center.X + d, center.Y + r));
                    if (hit != null) return hit;
                }

                // Colunas esquerda e direita do anel (sem repetir os cantos)
                for (int d = -r + step; d <= r - step; d += step)
                {
                    hit = TestarLinha(new Point(center.X - r, center.Y + d));
                    if (hit != null) return hit;

                    hit = TestarLinha(new Point(center.X + r, center.Y + d));
                    if (hit != null) return hit;
                }
            }
            return null;
        }

        private static double DistanciaPontoSegmentoQuad2D(double px, double py, double x1, double y1, double x2, double y2)
        {
            double dx = x2 - x1;
            double dy = y2 - y1;
            double lenQuad = dx * dx + dy * dy;
            if (lenQuad > 1e-12)
            {
                double t = ((px - x1) * dx + (py - y1) * dy) / lenQuad;
                if (t < 0.0) t = 0.0;
                else if (t > 1.0) t = 1.0;
                x1 += t * dx;
                y1 += t * dy;
            }
            double ex = px - x1;
            double ey = py - y1;
            return ex * ex + ey * ey;
        }

        public static bool SegmentoInterceptaRetangulo2D(double x1, double y1, double x2, double y2, double minX, double minY, double maxX, double maxY)
        {
            if (x1 >= minX && x1 <= maxX && y1 >= minY && y1 <= maxY) return true;
            if (x2 >= minX && x2 <= maxX && y2 >= minY && y2 <= maxY) return true;

            if (x1 < minX && x2 < minX) return false;
            if (x1 > maxX && x2 > maxX) return false;
            if (y1 < minY && y2 < minY) return false;
            if (y1 > maxY && y2 > maxY) return false;

            double dx = x2 - x1;
            double dy = y2 - y1;

            double[] p = { -dx, dx, -dy, dy };
            double[] q = { x1 - minX, maxX - x1, y1 - minY, maxY - y1 };

            double t0 = 0.0;
            double t1 = 1.0;

            for (int i = 0; i < 4; i++)
            {
                if (Math.Abs(p[i]) < 1e-12)
                {
                    if (q[i] < 0) return false;
                }
                else
                {
                    double t = q[i] / p[i];
                    if (p[i] < 0)
                    {
                        if (t > t1) return false;
                        if (t > t0) t0 = t;
                    }
                    else
                    {
                        if (t < t0) return false;
                        if (t < t1) t1 = t;
                    }
                }
            }

            return t0 <= t1;
        }

        public List<LinhaVisual3D> GetLinhasSelecaoRetangulo(Rect rectTela)
        {
            var retorno = new List<LinhaVisual3D>();
            var vp = this.View2D;
            if (vp == null || vp.ActualWidth <= 0 || vp.ActualHeight <= 0) return retorno;

            var orthoCam = vp.Camera as OrthographicCamera;
            if (orthoCam == null || orthoCam.Width <= 0 || !ObterEixosTela(orthoCam, out Vector3D right, out Vector3D up))
                return retorno;

            double unidadesPorPixel = orthoCam.Width / vp.ActualWidth;

            double xMinTela = rectTela.Left - (vp.ActualWidth * 0.5);
            double xMaxTela = rectTela.Right - (vp.ActualWidth * 0.5);
            double yMinTela = rectTela.Top - (vp.ActualHeight * 0.5);
            double yMaxTela = rectTela.Bottom - (vp.ActualHeight * 0.5);

            double rLeft = xMinTela * unidadesPorPixel;
            double rRight = xMaxTela * unidadesPorPixel;
            double rTop = -yMinTela * unidadesPorPixel;
            double rBottom = -yMaxTela * unidadesPorPixel;

            Point3D pMundoMin = orthoCam.Position + (right * rLeft) + (up * rBottom);
            Point3D pMundoMax = orthoCam.Position + (right * rRight) + (up * rTop);

            double boxMinX = Math.Min(pMundoMin.X, pMundoMax.X);
            double boxMaxX = Math.Max(pMundoMin.X, pMundoMax.X);
            double boxMinY = Math.Min(pMundoMin.Y, pMundoMax.Y);
            double boxMaxY = Math.Max(pMundoMin.Y, pMundoMax.Y);

            var children = vp.Children;
            int count = children.Count;
            for (int i = 0; i < count; i++)
            {
                var linha = children[i] as LinhaVisual3D;
                if (linha == null) continue;

                var pts = linha.Points;
                if (pts == null || pts.Count < 2) continue;

                Rect3D b = linha.Bounds;
                if (!b.IsEmpty)
                {
                    if (b.X + b.SizeX < boxMinX || b.X > boxMaxX ||
                        b.Y + b.SizeY < boxMinY || b.Y > boxMaxY)
                    {
                        continue;
                    }
                }

                int ptCount = pts.Count;
                for (int j = 0; j + 1 < ptCount; j += 2)
                {
                    Point3D p1 = pts[j];
                    Point3D p2 = pts[j + 1];

                    if (SegmentoInterceptaRetangulo2D(p1.X, p1.Y, p2.X, p2.Y, boxMinX, boxMinY, boxMaxX, boxMaxY))
                    {
                        retorno.Add(linha);
                        break;
                    }
                }
            }

            return retorno;
        }

        private LinhaVisual3D TestarLinha(Point p)
        {
            var result = VisualTreeHelper.HitTest(this.View2D, p);
            return result?.VisualHit as LinhaVisual3D;
        }

        public CAMViewerMVC MVC { get; set; } = new CAMViewerMVC();

        public CAMViewer()
        {
            InitializeComponent();
            this.DataContext = MVC;

            GarantirCameraOrtografica(this.viewPort2D);
            GarantirCameraOrtografica(this.viewPort3D);

            ConfigurarNavegacao(this.viewPort2D);
            this.viewPort2D.IsRotationEnabled = false;
            this.viewPort2D.RotateGesture = null;
            this.viewPort2D.RotateGesture2 = null;
            ConfigurarNavegacao(this.viewPort3D);

            this.viewPort2D.PreviewMouseWheel += ViewPort_PreviewMouseWheel;
            this.viewPort3D.PreviewMouseWheel += ViewPort_PreviewMouseWheel;
            this.viewPort2D.PreviewMouseLeftButtonDown += ViewPort_PreviewMouseLeftButtonDown_Medir;
            this.viewPort3D.PreviewMouseLeftButtonDown += ViewPort_PreviewMouseLeftButtonDown_Medir;
            this.viewPort2D.PreviewMouseMove += ViewPort_PreviewMouseMove_Medir;
            this.viewPort3D.PreviewMouseMove += ViewPort_PreviewMouseMove_Medir;
            this.PreviewKeyDown += CAMViewer_PreviewKeyDown_Medir;

            this.viewPort2D.LostMouseCapture += ViewPort_LimparCursor;
            this.viewPort2D.PreviewMouseUp += ViewPort_LimparCursor;
            this.viewPort3D.LostMouseCapture += ViewPort_LimparCursor;
            this.viewPort3D.PreviewMouseUp += ViewPort_LimparCursor;

            this.Unloaded += CAMViewer_Unloaded;
            LigarObservacaoCamera();

            AtualizarBotoesDXF(false);
        }

        private void ViewPort_LimparCursor(object sender, MouseEventArgs e)
        {
            if (Mouse.OverrideCursor != null)
            {
                Mouse.OverrideCursor = null;
            }
        }

        private void IniciarMonitoramento()
        {
            if (_renderingAtivo) return;
            _ultimoTick = _cronometro.Elapsed.TotalSeconds;
            CompositionTarget.Rendering += OnRendering;
            _renderingAtivo = true;
        }

        private void PararMonitoramento()
        {
            if (!_renderingAtivo) return;
            CompositionTarget.Rendering -= OnRendering;
            _renderingAtivo = false;
        }

        private void CAMViewer_Unloaded(object sender, RoutedEventArgs e)
        {
            PararMonitoramento();
        }

        /// <summary>
        /// Executa a cada frame: avan?a a anima??o de zoom e aplica o limite de pan.
        /// S? trabalha nos viewports vis?veis e s? recalcula o limite quando a c?mera mudou.
        /// </summary>
        private void OnRendering(object sender, EventArgs e)
        {
            double agora = _cronometro.Elapsed.TotalSeconds;
            double dt = agora - _ultimoTick;
            _ultimoTick = agora;
            if (dt <= 0) dt = 0.016;
            if (dt > 0.05) dt = 0.05;

            if (!_isInitializedZoom) return;

            ProcessarViewport(this.viewPort2D, _est2D, dt);
            ProcessarViewport(this.viewPort3D, _est3D, dt);
        }

        private void ProcessarViewport(HelixViewport3D vp, EstadoViewport est, double dt)
        {
            if (vp == null || !vp.IsVisible) return;

            var cam = vp.Camera as OrthographicCamera;
            if (cam == null) return;

            if (est.Animando)
            {
                AvancarZoom(vp, cam, est, dt);
            }

            if (_fracaoVisivelMinima <= 0) return;

            // Nada mudou desde o ?ltimo frame: n?o h? o que limitar
            if (est.CacheIgual(cam, vp)) return;

            AplicarLimitePan(vp, cam, est.Bounds);
            est.Salvar(cam, vp);
        }

        private void AtualizarBounds()
        {
            _est2D.Bounds = this.viewPort2D.Children.Count > 0
                ? Visual3DHelper.FindBounds(this.viewPort2D.Children)
                : Rect3D.Empty;
            _est3D.Bounds = this.viewPort3D.Children.Count > 0
                ? Visual3DHelper.FindBounds(this.viewPort3D.Children)
                : Rect3D.Empty;
            _est2D.CacheValido = false;
            _est3D.CacheValido = false;
            _boundsSujos = false;
        }

        private void LimparViewports()
        {
            if (painel_corte_3d != null) painel_corte_3d.Visibility = Visibility.Collapsed;
            if (canvas_corte_3d != null) canvas_corte_3d.Children.Clear();
            LimparMedicoes();
            Render2d.LimparViewport(this.viewPort3D);
            Render2d.LimparViewport(this.viewPort2D);
            _boundsSujos = true;
            _est2D.Resetar();
            _est3D.Resetar();
        }

        private void GarantirCameraOrtografica(HelixViewport3D viewport)
        {
            if (viewport == null) return;
            bool eh2D = ReferenceEquals(viewport, this.viewPort2D);
            double dist = eh2D ? 100000.0 : 50.0;
            var orthoExistente = viewport.Camera as OrthographicCamera;
            if (orthoExistente == null)
            {
                var antigaCam = viewport.Camera;
                var orthoCam = new OrthographicCamera
                {
                    Width = 10,
                    NearPlaneDistance = -dist,
                    FarPlaneDistance = dist
                };

                if (antigaCam != null)
                {
                    orthoCam.Position = antigaCam.Position;
                    orthoCam.LookDirection = antigaCam.LookDirection;
                    orthoCam.UpDirection = antigaCam.UpDirection;
                }

                viewport.Camera = orthoCam;
            }
            else if (orthoExistente.NearPlaneDistance >= 0 || (eh2D && orthoExistente.FarPlaneDistance < 10000.0))
            {
                orthoExistente.NearPlaneDistance = -dist;
                orthoExistente.FarPlaneDistance = dist;
            }
        }

        private void ViewPort_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (!_isInitializedZoom) return;

            var viewport = sender as HelixViewport3D;
            if (viewport == null) return;

            GarantirCameraOrtografica(viewport);

            var orthoCam = viewport.Camera as OrthographicCamera;
            if (orthoCam == null) return;

            e.Handled = true;
            if (e.Delta == 0) return;

            var est = (viewport == this.viewPort2D) ? _est2D : _est3D;

            double baseWidth = est.LarguraBase;
            if (baseWidth <= 0) baseWidth = 100;

            double fatorPasso = FATOR_ZOOM;
            double larguraMinima = (baseWidth / Math.Pow(FATOR_ZOOM, Math.Max(PassosZoomIn, 1))) / 3.0;
            double larguraMaxima = baseWidth * Math.Pow(FATOR_ZOOM, Math.Max(PassosZoomOut, 1)) * 3.0;

            // Para modelos 3D grandes (IFC / TecnoMetal 3D), amplia 3x o range de zoom para permitir
            // aproximar ate detalhes finos e afastar com folga do modelo inteiro.
            if (viewport == this.viewPort3D && (baseWidth > 5.0 || _modeloIfcAtual != null))
            {
                larguraMinima = Math.Min(larguraMinima, Math.Max(0.015, baseWidth / 1800.0));
                larguraMaxima = Math.Max(larguraMaxima, baseWidth * 30.0);
                if (baseWidth > 10.0) fatorPasso = 1.15;
            }

            // Parte do alvo atual (se estiver animando) para que v?rios cliques seguidos acumulem
            double referencia = est.Animando ? est.LarguraAlvo : orthoCam.Width;

            // Delta positivo = aproximar. Touchpads enviam deltas menores que 120 e geram passos proporcionais.
            double passos = e.Delta / 120.0;
            double novaLargura = referencia * Math.Pow(fatorPasso, -passos);
            novaLargura = Math.Max(larguraMinima, Math.Min(larguraMaxima, novaLargura));

            est.CursorZoom = e.GetPosition(viewport);

            if (ZoomSuave)
            {
                est.LarguraAlvo = novaLargura;
            }
            else
            {
                est.LarguraAlvo = double.NaN;
                AplicarLargura(viewport, orthoCam, est, novaLargura);
            }
        }

        /// <summary>
        /// D? um passo da anima??o de zoom em dire??o ? largura alvo.
        /// </summary>
        private void AvancarZoom(HelixViewport3D vp, OrthographicCamera cam, EstadoViewport est, double dt)
        {
            double w0 = cam.Width;
            double alvo = est.LarguraAlvo;

            if (w0 <= 0 || alvo <= 0)
            {
                est.LarguraAlvo = double.NaN;
                return;
            }

            // Interpola??o exponencial no espa?o logar?tmico: velocidade percebida constante em qualquer escala
            double k = 1.0 - Math.Exp(-dt / TAU_ZOOM);
            double w1 = w0 * Math.Pow(alvo / w0, k);

            if (Math.Abs(Math.Log(alvo / w1)) < 0.002)
            {
                w1 = alvo;
                est.LarguraAlvo = double.NaN;
            }

            AplicarLargura(vp, cam, est, w1);
        }

        /// <summary>
        /// Aplica a nova largura da c?mera ortogr?fica. Com ZoomNoCursor, desloca a c?mera
        /// para que o ponto sob o mouse continue no mesmo lugar da tela.
        /// </summary>
        private void AplicarLargura(HelixViewport3D vp, OrthographicCamera cam, EstadoViewport est, double novaLargura)
        {
            double w0 = cam.Width;

            if (ZoomNoCursor && vp.ActualWidth > 0 && vp.ActualHeight > 0 && w0 > 0)
            {
                Vector3D right, up;
                if (ObterEixosTela(cam, out right, out up))
                {
                    double s0 = w0 / vp.ActualWidth;
                    double s1 = novaLargura / vp.ActualWidth;

                    double cx = est.CursorZoom.X - vp.ActualWidth / 2.0;
                    double cy = est.CursorZoom.Y - vp.ActualHeight / 2.0;

                    cam.Position += ((right * cx) - (up * cy)) * (s0 - s1);
                }
            }

            cam.Width = novaLargura;
        }

        /// <summary>
        /// Obt?m os eixos "direita" e "cima" da tela, no espa?o do mundo.
        /// </summary>
        private static bool ObterEixosTela(OrthographicCamera cam, out Vector3D right, out Vector3D up)
        {
            right = new Vector3D();
            up = new Vector3D();

            Vector3D look = cam.LookDirection;
            Vector3D upCam = cam.UpDirection;
            if (look.LengthSquared < 1e-12 || upCam.LengthSquared < 1e-12) return false;

            look.Normalize();
            upCam.Normalize();

            right = Vector3D.CrossProduct(look, upCam);
            if (right.LengthSquared < 1e-12) return false;
            right.Normalize();

            up = Vector3D.CrossProduct(right, look);
            up.Normalize();
            return true;
        }

        /// <summary>
        /// Limita o pan no plano da tela (direita/cima da c?mera), independente da orienta??o da vista.
        /// A profundidade da c?mera nunca ? alterada.
        /// </summary>
        private void AplicarLimitePan(HelixViewport3D viewport, OrthographicCamera orthoCam, Rect3D bounds)
        {
            if (viewport == null || orthoCam == null || bounds.IsEmpty) return;
            if (viewport.ActualWidth <= 0 || viewport.ActualHeight <= 0) return;

            double camWidth = orthoCam.Width;
            if (double.IsNaN(camWidth) || camWidth <= 0) return;
            double camHeight = camWidth * (viewport.ActualHeight / viewport.ActualWidth);

            Vector3D right, up;
            if (!ObterEixosTela(orthoCam, out right, out up)) return;

            // Centro dos objetos
            var centro = new Point3D(
                bounds.X + bounds.SizeX / 2.0,
                bounds.Y + bounds.SizeY / 2.0,
                bounds.Z + bounds.SizeZ / 2.0);

            // Meia-extens?o da caixa projetada em cada eixo da tela
            double halfObjX = 0.5 * (Math.Abs(right.X) * bounds.SizeX + Math.Abs(right.Y) * bounds.SizeY + Math.Abs(right.Z) * bounds.SizeZ);
            double halfObjY = 0.5 * (Math.Abs(up.X) * bounds.SizeX + Math.Abs(up.Y) * bounds.SizeY + Math.Abs(up.Z) * bounds.SizeZ);

            // Deslocamento do centro dos objetos em rela??o ao centro da vista (no plano da tela)
            Vector3D delta = centro - orthoCam.Position;
            double dx = Vector3D.DotProduct(delta, right);
            double dy = Vector3D.DotProduct(delta, up);

            // Faixa m?nima que precisa continuar vis?vel (nunca maior que o pr?prio objeto)
            double minVisX = Math.Min(2.0 * halfObjX, camWidth * _fracaoVisivelMinima);
            double minVisY = Math.Min(2.0 * halfObjY, camHeight * _fracaoVisivelMinima);

            // Deslocamento m?ximo permitido do centro do objeto em rela??o ao centro da vista
            double maxDx = halfObjX + (camWidth / 2.0) - minVisX;
            double maxDy = halfObjY + (camHeight / 2.0) - minVisY;

            double dxLimitado = Math.Max(-maxDx, Math.Min(maxDx, dx));
            double dyLimitado = Math.Max(-maxDy, Math.Min(maxDy, dy));

            double corrigirX = dx - dxLimitado;
            double corrigirY = dy - dyLimitado;

            if (Math.Abs(corrigirX) > 1e-9 || Math.Abs(corrigirY) > 1e-9)
            {
                // Move a c?mera apenas no plano da tela, sem alterar a profundidade
                orthoCam.Position += (right * corrigirX) + (up * corrigirY);
            }
        }

        public void Abrir(string arq, bool extend = true)
        {
            CancelarCarregamento();
            LimparViewports();

            if (string.IsNullOrWhiteSpace(arq)) return;

            var ext = (arq.getExtensao() ?? "").ToUpperInvariant();
            if (ext == "CAM")
            {
                AbrirCAMAsync(arq, extend);
            }
            else if (ext == "DXF")
            {
                AbrirDXF(arq, extend);
            }
            else if (ext == "DWG")
            {
                AbrirDWG(arq, extend);
            }
            else if (ext == "IFC")
            {
                AbrirIFC(arq, extend);
            }
        }

        public void AbrirDXF(string caminho, bool extend = true)
        {
            AbrirDwgOuDxfAsync(caminho, extend);
        }

        public async void AbrirCAMAsync(string caminho, bool extend = true)
        {
            if (string.IsNullOrWhiteSpace(caminho)) return;

            CancelarCarregamento();
            int seq = Interlocked.Increment(ref _carregamentoSeq);
            _ctsIfc = new CancellationTokenSource();
            var token = _ctsIfc.Token;

            ArquivoCarregado = caminho;
            DxfCarregado = null;
            _modeloIfcAtual = null;
            _docDwgAtual = null;
            _vistasTecno2DAtual = null;
            _modoPlanificado = false;
            LimparViewports();
            AtualizarBotoesDXF(false);

            AplicarAbaPreferida(true, true);
            MostrarProgressoIFC(true, -1, "Carregando CAM...");

            try
            {
                var rcam = await Task.Run(() =>
                {
                    token.ThrowIfCancellationRequested();
                    if (!File.Exists(caminho)) return null;
                    return new ReadCAM(caminho);
                }, token);

                if (token.IsCancellationRequested || seq != Volatile.Read(ref _carregamentoSeq) || rcam == null) return;
                this.MVC.CAM = rcam;
                _isInitializedZoom = false;
                _zoomPendente = extend;
                Recarregar();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                ex.Log(descricao: "CAMViewer.AbrirCAMAsync: " + caminho);
                MostrarProgressoIFC(false, 0, "");
            }
        }

        public void AbrirDWG(string caminho, bool extend = true)
        {
            AbrirDwgOuDxfAsync(caminho, extend);
        }

        private async void AbrirDwgOuDxfAsync(string caminho, bool extend = true)
        {
            if (string.IsNullOrWhiteSpace(caminho)) return;

            CancelarCarregamento();
            int seq = Interlocked.Increment(ref _carregamentoSeq);
            _ctsIfc = new CancellationTokenSource();
            var token = _ctsIfc.Token;

            ArquivoCarregado = caminho;
            DxfCarregado = null;
            this.MVC.CAM = null;
            _modeloIfcAtual = null;
            _docDwgAtual = null;
            _vistasTecno2DAtual = null;
            LimparViewports();

            if (grid_cam_2d_visual != null) grid_cam_2d_visual.Visibility = Visibility.Collapsed;
            if (grid_dxf_2d_helix != null) grid_dxf_2d_helix.Visibility = Visibility.Visible;
            if (bd_layouts_dxf != null) bd_layouts_dxf.Visibility = Visibility.Collapsed;
            Set2D();

            string nomeArq = Path.GetFileName(caminho);
            MostrarProgressoIFC(true, -1, "Carregando " + nomeArq + "...");

            try
            {
                // Detecta automaticamente modelos 3D do TecnoMetal (TEC_PROFILE3D / TEC_BOLTS3D)
                _modeloTecnoAtual = null;
                _textoIfcAtual = null;
                if (caminho.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase))
                {
                    var resultadoTecno = await Task.Run(() =>
                    {
                        token.ThrowIfCancellationRequested();
                        if (!File.Exists(caminho) || !TecnoMetalDwgLeitor.ContemEntidadesTecnoMetal(caminho))
                            return null;

                        var modeloTecno = TecnoMetalDwgLeitor.LerArquivo(caminho, true, (atual, total, msg) =>
                        {
                            if (token.IsCancellationRequested) return;
                            int pct = total > 0 ? Math.Max(0, Math.Min(45, (atual * 45) / total)) : -1;
                            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                            {
                                if (!token.IsCancellationRequested) MostrarProgressoIFC(true, pct, msg);
                            }));
                        }, token);

                        if (token.IsCancellationRequested || modeloTecno == null || (modeloTecno.Pecas.Count == 0 && modeloTecno.Parafusos.Count == 0))
                            return null;

                        // Em modelos TecnoMetal muito grandes (>3000 pe?as), desativa furos (e parafusos >8000) no PREVIEW 3D
                        // para manter carregamento r?pido e navega??o leve (a exporta??o IFC continua 100% completa).
                        bool modeloGrande = modeloTecno.Pecas.Count > 3000;
                        var opcoes = new OpcoesExportacaoIfc
                        {
                            NomeProjeto = Path.GetFileNameWithoutExtension(caminho),
                            IncluirChapas = true,
                            IncluirPerfis = true,
                            IncluirParafusos = true,
                            IncluirFuros = true,
                            ApenasModelSpace = true,
                            CentralizarNaOrigem = true
                        };

                        string textoIfc = TecnoMetalIfcExportador.GerarIfcTexto(modeloTecno, opcoes, (atual, total, msg) =>
                        {
                            if (token.IsCancellationRequested) return;
                            int pct = 45 + (total > 0 ? Math.Max(0, Math.Min(25, (atual * 25) / total)) : 0);
                            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                            {
                                if (!token.IsCancellationRequested) MostrarProgressoIFC(true, pct, msg);
                            }));
                        }, token);

                        if (token.IsCancellationRequested || string.IsNullOrEmpty(textoIfc))
                            return null;

                        var modeloIfc = IfcLeitor.LerTexto(textoIfc, (atual, total, msg) =>
                        {
                            if (token.IsCancellationRequested) return;
                            int pct = 70 + (total > 0 ? Math.Max(0, Math.Min(28, (atual * 28) / total)) : 0);
                            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                            {
                                if (!token.IsCancellationRequested) MostrarProgressoIFC(true, pct, msg);
                            }));
                        }, token);

                        if (modeloIfc != null)
                        {
                            var desl = opcoes.CentralizarNaOrigem
                                ? TecnoMetalIfcExportador.CalcularCentro(modeloTecno, opcoes)
                                : IfcVetor.Zero;
                            DwgMalhaIfcExportador.AnexarMalhas3DNoModeloIfc(modeloIfc, caminho, desl, null, token);
                            LayersWindow.AplicarEstadoInicialLayers(modeloIfc);
                        }
                        return Tuple.Create(modeloTecno, modeloIfc, textoIfc);
                    }, token);

                    if (token.IsCancellationRequested)
                    {
                        MostrarProgressoIFC(false, 0, "");
                        return;
                    }

                    if (resultadoTecno != null && resultadoTecno.Item2 != null && resultadoTecno.Item2.Elementos.Count > 0)
                    {
                        _modeloTecnoAtual = resultadoTecno.Item1;
                        _textoIfcAtual = resultadoTecno.Item3;
                        MostrarProgressoIFC(true, 98, "Renderizando modelo 3D TecnoMetal...");
                        AbrirModeloIFC(resultadoTecno.Item2, caminho, extend, _modeloTecnoAtual.VistaAtiva);
                        AtualizarBarraLayoutsTecnoMetalAsync(caminho, seq, token);
                        return;
                    }
                }
                // Para arquivos .DWG comuns (n?o TecnoMetal), renderiza diretamente via ACadSharp (sem converter para DXF!)
                if (caminho.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase))
                {
                    var resDwg = await Task.Run(() =>
                    {
                        return RenderACadSharp.CarregarDwgDireto(CacheArquivoPreview.ObterCopiaTemporaria(caminho), (atual, total, msg) =>
                        {
                            if (token.IsCancellationRequested || seq != _carregamentoSeq) return;
                            int pct = atual < 0 ? -1 : (total > 0 ? Math.Max(0, Math.Min(100, (atual * 100) / total)) : -1);
                            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                            {
                                if (seq == _carregamentoSeq && !token.IsCancellationRequested) MostrarProgressoIFC(true, pct, msg);
                            }));
                        }, token);
                    }, token);

                    if (token.IsCancellationRequested || seq != Volatile.Read(ref _carregamentoSeq)) return;

                    if (resDwg != null)
                    {
                        MostrarProgressoIFC(true, 98, resDwg.ModoLeve ? "Renderizando DWG (modo leve)..." : "Renderizando DWG...");
                        await Dispatcher.InvokeAsync(() =>
                        {
                            if (token.IsCancellationRequested || seq != Volatile.Read(ref _carregamentoSeq)) return;
                            AbrirDwgDireto(resDwg, caminho, extend);
                            AtualizarBotoesDXF(true);
                        }, DispatcherPriority.Background);
                    }
                    // Nunca converte DWG para DXF: leitura sempre direta via ACadSharp
                    return;
                }

                netDxf.DxfDocument dxf = null;
                string copiaDxf = CacheArquivoPreview.ObterCopiaTemporaria(caminho);
                try
                {
                    dxf = await Task.Run(() =>
                    {
                        return DwgLoader.CarregarDwgOuDxf(copiaDxf, (atual, total, msg) =>
                        {
                            if (token.IsCancellationRequested || seq != _carregamentoSeq) return;
                            int pct = atual < 0 ? -1 : (total > 0 ? Math.Max(0, Math.Min(100, (atual * 100) / total)) : -1);
                            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                            {
                                if (seq == _carregamentoSeq && !token.IsCancellationRequested) MostrarProgressoIFC(true, pct, msg);
                            }));
                        }, token);
                    }, token);
                }
                catch (OperationCanceledException) { throw; }
                catch
                {
                    // Fallback para DXFs de versoes antigas (ex.: AutoCAD R12) nao suportados pelo netDxf
                    dxf = null;
                }

                if (token.IsCancellationRequested || seq != Volatile.Read(ref _carregamentoSeq)) return;

                if (dxf == null)
                {
                    var resDxf = await Task.Run(() => RenderACadSharp.CarregarDwgDireto(copiaDxf, null, token), token);
                    if (token.IsCancellationRequested || seq != Volatile.Read(ref _carregamentoSeq) || resDxf == null) return;
                    await Dispatcher.InvokeAsync(() =>
                    {
                        if (token.IsCancellationRequested || seq != Volatile.Read(ref _carregamentoSeq)) return;
                        AbrirDwgDireto(resDxf, caminho, extend);
                        AtualizarBotoesDXF(true);
                    }, DispatcherPriority.Background);
                    return;
                }

                MostrarProgressoIFC(true, 95, "Renderizando desenho...");
                await Dispatcher.InvokeAsync(() =>
                {
                    if (token.IsCancellationRequested || seq != Volatile.Read(ref _carregamentoSeq)) return;
                    Abrir(dxf, extend);
                    AtualizarBotoesDXF(true);
                }, DispatcherPriority.Background);
            }
            catch (OperationCanceledException)
            {
                if (seq == Volatile.Read(ref _carregamentoSeq)) LimparViewports();
            }
            catch (Exception ex)
            {
                ex.Log(descricao: "CAMViewer.AbrirDwgOuDxfAsync: " + caminho);
            }
            finally
            {
                if (seq == Volatile.Read(ref _carregamentoSeq))
                    MostrarProgressoIFC(false, 0, "");
            }
        }

        private int _carregamentoSeq = 0;
        private CancellationTokenSource _ctsIfc;
        private bool _modoPlanificado = false;
        private string _layoutDxfAtivo = "Model";
        private IfcModeloLido _modeloIfcAtual;
        private ACadSharp.CadDocument _docDwgAtual;
        private List<Vista2DTecnoMetal> _vistasTecno2DAtual;
        private ModeloTecnoMetal _modeloTecnoAtual;
        private string _textoIfcAtual;

        /// <summary>
        /// Carrega qualquer arquivo .IFC de forma ass?ncrona no View3D, exibindo barra de progresso e op??o de cancelar.
        /// </summary>
        /// <summary>
        /// Renderiza um IfcModeloLido j? carregado em background (evitando leitura duplicada).
        /// </summary>
        private void AbrirDwgDireto(ResultadoDwgDireto res, string caminho, bool extend)
        {
            if (res == null) return;
            ArquivoCarregado = caminho;
            DxfCarregado = null;
            this.MVC.CAM = null;
            _modoPlanificado = false;
            LimparViewports();
            _docDwgAtual = res.Documento;
            _vistasTecno2DAtual = res.VistasTecnoMetal2D;
            _layoutDxfAtivo = string.IsNullOrWhiteSpace(res.LayoutAtivo) ? "Model" : res.LayoutAtivo;

            if (res.Eh3D)
            {
                AplicarAbaPreferida(true, false);
                viewPort3D.Children.Add(Gera3d.Luz());
                RenderACadSharp.AplicarNoViewport(viewPort3D, res);
                this.viewPort3D.ShowCoordinateSystem = _opcoesRender3D.MostrarUcsHelix;
                AtualizarUcsIcon3D();
                this.viewPort3D.ShowFieldOfView = false;
                this.viewPort3D.ShowViewCube = _opcoesRender3D.MostrarViewCube;
                this.viewPort3D.ShowCameraTarget = false;
                this.viewPort3D.ShowCameraInfo = false;
                AtualizarBarraLayoutsDwgDireto(res.Layouts, _layoutDxfAtivo);
                AtualizarBounds();
                if (extend)
                {
                    AplicarVistaCad3D(res.VistaAtiva);
                    ZoomExtend();
                }
            }
            else
            {
                if (grid_cam_2d_visual != null) grid_cam_2d_visual.Visibility = Visibility.Collapsed;
                if (grid_dxf_2d_helix != null) grid_dxf_2d_helix.Visibility = Visibility.Visible;
                Set2D();
                viewPort2D.Children.Add(Gera3d.Luz());
                RenderACadSharp.AplicarNoViewport(viewPort2D, res);
                AtualizarBarraLayoutsDwgDireto(res.Layouts, _layoutDxfAtivo);
                SetView2D();
                AtualizarBounds();
                if (extend)
                {
                    ZoomExtend();
                }
            }
        }

        public void AbrirModeloIFC(IfcModeloLido modelo, string caminho = null, bool extend = true, VistaCad3D vistaCad = null)
        {
            CancelarCarregamentoIFC();
            MostrarProgressoIFC(false, 0, "");

            ArquivoCarregado = caminho;
            DxfCarregado = null;
            this.MVC.CAM = null;
            _modoPlanificado = false;
            LimparViewports();

            AplicarAbaPreferida(true, false);

            if (modelo == null || modelo.Elementos.Count == 0)
            {
                AtualizarBotaoPlanificado();
                return;
            }

            viewPort3D.Children.Add(Gera3d.Luz());
            double tamUcs = modelo.TemGeometria
                ? Math.Max(0.1, (modelo.Max - modelo.Min).Comprimento * RenderIFC.ESCALA_MM_PARA_M * 0.08)
                : 0.25;
AtualizarBotaoPlanificado();

            _modeloIfcAtual = modelo;
            RenderIFC.Renderizar(viewPort3D, modelo, _opcoesRender3D);
            RenderizarGrid3D(viewPort3D, modelo);

            this.viewPort3D.ShowCoordinateSystem = _opcoesRender3D.MostrarUcsHelix;
            this.viewPort3D.ShowFieldOfView = false;
            this.viewPort3D.ShowViewCube = _opcoesRender3D.MostrarViewCube;
            this.viewPort3D.ShowCameraTarget = false;
            this.viewPort3D.ShowCameraInfo = false;

            AtualizarBounds();
            if (extend)
            {
                AplicarVistaCad3D(vistaCad);
                ZoomExtend();
            }
        }

        public static void RenderizarGrid3D(HelixViewport3D vp, IfcModeloLido modelo)
        {
            if (vp == null || modelo == null || modelo.Grid == null || !modelo.Grid.TemEixos || !modelo.Grid.Visivel) return;

            var grid = modelo.Grid;
            var eixosX = grid.EixosX.Where(e => e.Visivel).OrderBy(e => e.CoordenadaMm).ToList();
            var eixosY = grid.EixosY.Where(e => e.Visivel).OrderBy(e => e.CoordenadaMm).ToList();
            if (eixosX.Count == 0 && eixosY.Count == 0) return;

            const double esc = RenderIFC.ESCALA_MM_PARA_M;
            double folga = Math.Max(1000.0, grid.FolgaMm);
            double minX = (eixosX.Count > 0 ? Math.Min(modelo.Min.X, eixosX[0].CoordenadaMm) : modelo.Min.X) - folga;
            double maxX = (eixosX.Count > 0 ? Math.Max(modelo.Max.X, eixosX[eixosX.Count - 1].CoordenadaMm) : modelo.Max.X) + folga;
            double minY = (eixosY.Count > 0 ? Math.Min(modelo.Min.Y, eixosY[0].CoordenadaMm) : modelo.Min.Y) - folga;
            double maxY = (eixosY.Count > 0 ? Math.Max(modelo.Max.Y, eixosY[eixosY.Count - 1].CoordenadaMm) : modelo.Max.Y) + folga;
            double z = grid.CotaZMm * esc;

            var ptsGrid = new Point3DCollection();
            var corEixo = Color.FromRgb(217, 70, 239); // Roxo/Magenta padrão global de eixos
            var bgRotulo = new SolidColorBrush(Color.FromRgb(134, 25, 143));

            Action<string, Point3D> addRotulo = (texto, pos) =>
            {
                if (string.IsNullOrWhiteSpace(texto)) return;
                vp.Children.Add(new BillboardTextVisual3D
                {
                    Text = " " + texto + " ",
                    Position = pos,
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    Background = bgRotulo,
                    Padding = new Thickness(4, 1, 4, 1)
                });
            };

            foreach (var ex in eixosX)
            {
                double x = ex.CoordenadaMm * esc;
                ptsGrid.Add(new Point3D(x, minY * esc, z));
                ptsGrid.Add(new Point3D(x, maxY * esc, z));
                addRotulo(ex.Nome, new Point3D(x, (minY - 350.0) * esc, z));
                addRotulo(ex.Nome, new Point3D(x, (maxY + 350.0) * esc, z));
            }
            foreach (var ey in eixosY)
            {
                double y = ey.CoordenadaMm * esc;
                ptsGrid.Add(new Point3D(minX * esc, y, z));
                ptsGrid.Add(new Point3D(maxX * esc, y, z));
                addRotulo(ey.Nome, new Point3D((minX - 350.0) * esc, y, z));
                addRotulo(ey.Nome, new Point3D((maxX + 350.0) * esc, y, z));
            }

            if (ptsGrid.Count > 0)
            {
                ptsGrid.Freeze();
                vp.Children.Add(new LinesVisual3D { Points = ptsGrid, Color = corEixo, Thickness = 1.4 });
            }
        }

        private void AplicarVistaCad3D(VistaCad3D vista)
        {
            if (vista == null || !vista.Valida || this.viewPort3D == null) return;
            GarantirCameraOrtografica(this.viewPort3D);
            var cam = this.viewPort3D.Camera as ProjectionCamera;
            if (cam == null) return;

            // No AutoCAD, VPort.Direction aponta do alvo para o observador -> LookDirection e o inverso
            var look = new Vector3D(-vista.Direcao.X, -vista.Direcao.Y, -vista.Direcao.Z);
            if (look.LengthSquared < 1e-12) return;
            look.Normalize();

            var up = Math.Abs(look.Z) < 0.99 ? new Vector3D(0, 0, 1) : new Vector3D(0, 1, 0);
            // Ortogonaliza Up contra Look
            up = up - Vector3D.DotProduct(up, look) * look;
            if (up.LengthSquared < 1e-12) up = new Vector3D(0, 1, 0);
            up.Normalize();

            // Aplica TwistAngle (radianos) ao redor do eixo de visao se presente
            if (Math.Abs(vista.AnguloTwistRad) > 1e-6)
            {
                double angGraus = vista.AnguloTwistRad * (180.0 / Math.PI);
                var rot = new RotateTransform3D(new AxisAngleRotation3D(look, angGraus));
                up = rot.Transform(up);
                up.Normalize();
            }

            cam.LookDirection = look;
            cam.UpDirection = up;
        }

        public async void AbrirIFCGerado(Func<CancellationToken, string> gerarArquivoIfc, bool extend = true)
        {
            if (gerarArquivoIfc == null) return;

            CancelarCarregamentoIFC();
            int seq = Interlocked.Increment(ref _carregamentoSeq);
            _ctsIfc = new CancellationTokenSource();
            var token = _ctsIfc.Token;

            DxfCarregado = null;
            this.MVC.CAM = null;
            LimparViewports();
            AplicarAbaPreferida(true, false);
            MostrarProgressoIFC(true, -1, "Gerando modelo IFC 3D...");

            string caminho = null;
            try
            {
                caminho = await Task.Run(() => gerarArquivoIfc(token));
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested) ex.Log(descricao: "CAMViewer.AbrirIFCGerado");
            }

            if (token.IsCancellationRequested || seq != _carregamentoSeq || string.IsNullOrWhiteSpace(caminho) || !File.Exists(caminho))
            {
                MostrarProgressoIFC(false, 0, "");
                return;
            }

            AbrirIFC(caminho, extend);
        }

        public async void AbrirIFC(string caminho, bool extend = true)
        {
            if (string.IsNullOrWhiteSpace(caminho) || !File.Exists(caminho)) return;

            CancelarCarregamentoIFC();
            int seq = Interlocked.Increment(ref _carregamentoSeq);
            _ctsIfc = new CancellationTokenSource();
            var token = _ctsIfc.Token;

            ArquivoCarregado = caminho;
            DxfCarregado = null;
            this.MVC.CAM = null;
            LimparViewports();

            AplicarAbaPreferida(true, false);

            MostrarProgressoIFC(true, 0, "Abrindo arquivo IFC...");

            try
            {
                var modelo = await Task.Run(() =>
                {
                    return IfcLeitor.LerArquivo(CacheArquivoPreview.ObterCopiaTemporaria(caminho), (atual, total, msg) =>
                    {
                        if (token.IsCancellationRequested || seq != _carregamentoSeq) return;
                        int pct = total > 0 ? Math.Max(0, Math.Min(100, (atual * 100) / total)) : 0;
                        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                        {
                            if (seq == _carregamentoSeq && !token.IsCancellationRequested)
                                MostrarProgressoIFC(true, pct, msg);
                        }));
                    }, token);
                }, token);

                if (token.IsCancellationRequested || modelo == null)
                {
                    MostrarProgressoIFC(false, 0, "");
                    return;
                }

                MostrarProgressoIFC(true, 98, "Renderizando malhas 3D...");

                Render2d.LimparViewport(viewPort3D);
                viewPort3D.Children.Add(Gera3d.Luz());
                double tamUcs = modelo.TemGeometria
                    ? Math.Max(0.1, (modelo.Max - modelo.Min).Comprimento * RenderIFC.ESCALA_MM_PARA_M * 0.08)
                    : 0.25;
AtualizarBotaoPlanificado();

                _modeloIfcAtual = modelo;
            RenderIFC.Renderizar(viewPort3D, modelo, _opcoesRender3D);
            RenderizarGrid3D(viewPort3D, modelo);

                this.viewPort3D.ShowCoordinateSystem = _opcoesRender3D.MostrarUcsHelix;
                AtualizarUcsIcon3D();
                this.viewPort3D.ShowFieldOfView = false;
                this.viewPort3D.ShowViewCube = _opcoesRender3D.MostrarViewCube;
                this.viewPort3D.ShowCameraTarget = false;
                this.viewPort3D.ShowCameraInfo = false;

                AtualizarBounds();
                if (extend)
                {
                    Isometric();
                    ZoomExtend();
                }
            }
            catch (OperationCanceledException)
            {
                Render2d.LimparViewport(viewPort3D);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erro ao carregar arquivo IFC:\n" + ex.Message, "IFC 3D", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                Interlocked.Increment(ref _carregamentoSeq);
                MostrarProgressoIFC(false, 0, "");
            }
        }

        public void CancelarCarregamento()
        {
            Interlocked.Increment(ref _carregamentoSeq);
            if (_ctsIfc != null)
            {
                try { _ctsIfc.Cancel(); } catch { }
                _ctsIfc.Dispose();
                _ctsIfc = null;
            }
            MostrarProgressoIFC(false, 0, "");
        }

        public void CancelarCarregamentoIFC() => CancelarCarregamento();

        private void MostrarProgressoIFC(bool visivel, int pct, string texto)
        {
            if (bd_progresso_ifc == null) return;
            bd_progresso_ifc.Visibility = visivel ? Visibility.Visible : Visibility.Collapsed;
            if (pb_progresso_ifc != null)
            {
                if (pct < 0)
                {
                    pb_progresso_ifc.IsIndeterminate = true;
                }
                else
                {
                    pb_progresso_ifc.IsIndeterminate = false;
                    pb_progresso_ifc.Value = Math.Max(0, Math.Min(100, pct));
                }
            }
            if (lbl_pct_ifc != null)
            {
                lbl_pct_ifc.Text = pct < 0 ? "" : (pct + "%");
            }
            if (lbl_progresso_ifc != null && !string.IsNullOrEmpty(texto))
            {
                lbl_progresso_ifc.Text = texto;
            }
        }

        private void cancelar_ifc_click(object sender, RoutedEventArgs e)
        {
            CancelarCarregamentoIFC();
            MostrarProgressoIFC(false, 0, "");
        }

        private void AtualizarBotaoPlanificado()
        {
            if (bt_planificado == null) return;
            bool pode = this.MVC.CAM != null && this.MVC.CAM.PodeVerPlanificado();
            bt_planificado.Visibility = pode ? Visibility.Visible : Visibility.Collapsed;
            bt_planificado.IsChecked = pode && _modoPlanificado;
            if (txt_planificado != null)
            {
                txt_planificado.Text = _modoPlanificado ? "Dobrado 3D" : "Planificado";
            }
        }

        private void alternar_planificado_click(object sender, RoutedEventArgs e)
        {
            if (this.MVC.CAM == null) return;
            _modoPlanificado = !_modoPlanificado;
            _zoomPendente = true;
            Recarregar();
        }

        private void abrir_ifc_click(object sender, RoutedEventArgs e)
        {
            var ofd = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Arquivos IFC (*.ifc)|*.ifc|Todos os arquivos (*.*)|*.*",
                Title = "Abrir arquivo IFC 3D"
            };
            if (ofd.ShowDialog() == true)
            {
                AbrirIFC(ofd.FileName, true);
            }
        }

        public void Abrir(ReadCAM arq, bool extend = true)
        {
            Abrir(arq, extend, false);
        }

        public void Abrir(ReadCAM arq, bool extend, bool ignorarCache)
        {
            if (!ignorarCache)
            {
                LimparViewports();
                AplicarAbaPreferida(true, true);
            }

            this.MVC.CAM = arq;
            ArquivoCarregado = (arq != null && !string.IsNullOrWhiteSpace(arq.Arquivo)) ? arq.Arquivo : null;
            _modeloIfcAtual = null;
            _docDwgAtual = null;
            _vistasTecno2DAtual = null;
            if (!ignorarCache)
            {
                _modoPlanificado = false;
                _isInitializedZoom = false;
            }

            if (ignorarCache)
            {
                RedesenharCam2DAtual();
            }

            _zoomPendente = extend;
            Recarregar(ignorarCache);
        }

        public void Abrir(Cam arq, bool extend = true)
        {
            this.MVC.CAM = arq.GetReadCam();
            Abrir(this.MVC.CAM, extend);
        }

        public void Abrir(netDxf.DxfDocument dxfDocument, bool extend = true, int maxZoom = 45, double fatorAproximacao = 0.5)
        {
            this.DxfCarregado = dxfDocument;
            _modeloIfcAtual = null;
            _docDwgAtual = null;
            _vistasTecno2DAtual = null;
            this.MVC.CAM = null;
            this.PassosZoomIn = maxZoom;
            this.FatorAproximacao = fatorAproximacao;
            LimparViewports();

            if (grid_cam_2d_visual != null) grid_cam_2d_visual.Visibility = Visibility.Collapsed;
            if (grid_dxf_2d_helix != null) grid_dxf_2d_helix.Visibility = Visibility.Visible;

            var layouts = Render2dLayouts.ObterLayouts(dxfDocument);
            _layoutDxfAtivo = Render2dLayouts.EscolherLayoutPrioritario(layouts);
            AtualizarBarraLayoutsDXF(layouts, _layoutDxfAtivo);
            Render2dLayouts.RenderizarLayout(dxfDocument, this.viewPort2D, _layoutDxfAtivo);
            Set2D();

            bool arqExiste = !string.IsNullOrEmpty(ArquivoCarregado) && System.IO.File.Exists(ArquivoCarregado);
            AtualizarBotoesDXF(arqExiste);

            if (extend)
            {
                _isInitializedZoom = false;
                this.ZoomExtend();
            }
            else
            {
                AtualizarBounds();
                if (this.viewPort2D?.Camera is OrthographicCamera ortho2D && _est2D.LarguraBase <= 1.0 && ortho2D.Width > 0)
                {
                    _est2D.LarguraBase = ortho2D.Width;
                }
                _isInitializedZoom = true;
            }
        }

        public void Set2D()
        {
            AplicarAbaPreferida(false, true);
            this.viewPort2D.IsRotationEnabled = false;
            this.viewPort2D.RotateGesture = null;
            this.viewPort2D.RotateGesture2 = null;
            GarantirCameraOrtografica(this.viewPort2D);
            SetView2D();
        }

        public Rect3D? Bounds { get; private set; }

        public void Recarregar()
        {
            Recarregar(false);
        }

        public async void Recarregar(bool ignorarCache)
        {
            var camAtual = this.MVC.CAM;
            if (camAtual == null)
            {
                if (_zoomPendente)
                {
                    _zoomPendente = false;
                    ZoomExtend();
                }
                return;
            }

            CancelarCarregamento();
            int seq = Interlocked.Increment(ref _carregamentoSeq);
            _ctsIfc = new CancellationTokenSource();
            var token = _ctsIfc.Token;
            bool planificado = _modoPlanificado;

            MostrarProgressoIFC(true, -1, "Gerando modelo 3D...");

            try
            {
                // Pipeline pesado 100% em Background Thread (nunca trava a UI principal!)
                var modeloIfc = await Task.Run(() =>
                {
                    token.ThrowIfCancellationRequested();
                    string textoIfc = null;
                    string arqCacheIfc = null;
                    string sufixoCache = planificado ? "PLAN_V4" : "3D_V4";
                    if (!ignorarCache && !string.IsNullOrWhiteSpace(camAtual.Arquivo) &&
                        CachePreview.ExisteCacheValido(camAtual.Arquivo, ".ifc", out arqCacheIfc, sufixoCache))
                    {
                        try { textoIfc = File.ReadAllText(arqCacheIfc); } catch { textoIfc = null; }
                    }
                    if (string.IsNullOrEmpty(textoIfc))
                    {
                        token.ThrowIfCancellationRequested();
                        textoIfc = camAtual.GerarTextoIFC(planificado);
                        if (!ignorarCache && !string.IsNullOrWhiteSpace(camAtual.Arquivo))
                        {
                            string destCache = CachePreview.ObterCaminhoCache(camAtual.Arquivo, ".ifc", sufixoCache);
                            CachePreview.SalvarTextoAtomico(destCache, textoIfc);
                        }
                    }
                    token.ThrowIfCancellationRequested();
                    return IfcLeitor.LerTexto(textoIfc, null, token);
                }, token);

                if (token.IsCancellationRequested || !ReferenceEquals(this.MVC.CAM, camAtual))
                {
                    return;
                }

                Render2d.LimparViewport(viewPort3D);
                viewPort3D.Children.Add(Gera3d.Luz());
                double compM = Math.Max(0.2, camAtual.Formato.GetComprimento() * RenderIFC.ESCALA_MM_PARA_M);
                viewPort3D.AddUCSIcon(Math.Max(0.08, compM * 0.08));
                viewPort3D.ShowCameraTarget = true;

                AtualizarBotaoPlanificado();

                _modeloIfcAtual = modeloIfc;
                RenderIFC.Renderizar(viewPort3D, modeloIfc, _opcoesRender3D);
                AtualizarCorte3D(camAtual);

                // Aba 2D para CAMs: detalhamento t?cnico visual rico fora de escala
                if (bd_layouts_dxf != null) bd_layouts_dxf.Visibility = Visibility.Collapsed;
                if (grid_dxf_2d_helix != null) grid_dxf_2d_helix.Visibility = Visibility.Collapsed;
                if (grid_cam_2d_visual != null) grid_cam_2d_visual.Visibility = Visibility.Visible;
                AtualizarBotoesModo();
                RedesenharCam2DAtual();
                if (this.grid_vista_2d != null && this.grid_vista_2d.Visibility == Visibility.Visible)
                {
                    Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
                    {
                        if (ReferenceEquals(this.MVC?.CAM, camAtual) && canvas_cam_2d != null)
                            RedesenharCam2DAtual();
                    }));
                }

                this.viewPort3D.ShowCoordinateSystem = _opcoesRender3D.MostrarUcsHelix;
                AtualizarUcsIcon3D();
                this.viewPort3D.ShowFieldOfView = false;
                this.viewPort3D.ShowViewCube = _opcoesRender3D.MostrarViewCube;
                this.viewPort3D.ShowCameraTarget = false;
                this.viewPort3D.ShowCameraInfo = false;

                this.viewPort2D.ShowCoordinateSystem = false;
                this.viewPort2D.ShowFieldOfView = false;
                this.viewPort2D.ShowViewCube = false;
                this.viewPort2D.ShowCameraTarget = false;
                this.viewPort2D.ShowCameraInfo = false;
                this.viewPort2D.IsRotationEnabled = false;

                if (_modoPlanificado) Top(); else Isometric();
                SetView2D();
                AtualizarBounds();

                if (_zoomPendente)
                {
                    _zoomPendente = false;
                    ZoomExtend();
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                ex.Log(descricao: "CAMViewer.Recarregar");
            }
            finally
            {
                if (!token.IsCancellationRequested)
                {
                    MostrarProgressoIFC(false, 0, "");
                }
            }
        }

        private void SetView2D()
        {
            ControleCamera.Setar(viewPort2D, ControleCamera.eCameraViews.Top, 0);
        }

        private void Front()
        {
            ControleCamera.Setar(this.viewPort3D, ControleCamera.eCameraViews.Top, 0);
            ControleCamera.Setar(viewPort2D, ControleCamera.eCameraViews.Right, 0);
        }

        private void front(object sender, RoutedEventArgs e) => Front();
        private void recarregar(object sender, RoutedEventArgs e) => Recarregar();
        private void top(object sender, RoutedEventArgs e) { ControleCamera.Setar(this.viewPort3D, ControleCamera.eCameraViews.Right, 0); SetView2D(); }
        private void bottom(object sender, RoutedEventArgs e) { ControleCamera.Setar(this.viewPort3D, ControleCamera.eCameraViews.Left, 0); SetView2D(); }
        private void left(object sender, RoutedEventArgs e) { ControleCamera.Setar(this.viewPort3D, ControleCamera.eCameraViews.Back, 0); SetView2D(); }
        private void right(object sender, RoutedEventArgs e) { ControleCamera.Setar(this.viewPort3D, ControleCamera.eCameraViews.Bottom, 0); SetView2D(); }
        private void zom_ex(object sender, RoutedEventArgs e) => ZoomExtend();

        private string ObterCaminhoArquivoAtual()
        {
            if (!string.IsNullOrWhiteSpace(_arquivoCarregado) && System.IO.File.Exists(_arquivoCarregado))
                return _arquivoCarregado;
            if (this.MVC?.CAM != null && !string.IsNullOrWhiteSpace(this.MVC.CAM.Arquivo) && System.IO.File.Exists(this.MVC.CAM.Arquivo))
                return this.MVC.CAM.Arquivo;
            return _arquivoCarregado;
        }

        public void AtualizarBotaoAbrirExterno()
        {
            if (bt_abrir_externamente == null) return;
            string caminho = ObterCaminhoArquivoAtual();
            bool existe = !string.IsNullOrWhiteSpace(caminho) && System.IO.File.Exists(caminho);
            bt_abrir_externamente.IsEnabled = existe;
        }

        public void AtualizarBotoesDXF(bool arquivoExiste)
        {
            AtualizarBotaoAbrirExterno();
            if (bt_exportar_dxf != null)
            {
                bt_exportar_dxf.Visibility = (DxfCarregado != null && !arquivoExiste) ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        public static void AbrirArquivoSeguro(string caminho)
        {
            if (string.IsNullOrEmpty(caminho) || !System.IO.File.Exists(caminho)) return;

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"\"{caminho}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                MessageBox.Show("N?o foi poss?vel abrir o arquivo externamente:\n" + ex.Message, "Erro", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void abrir_externamente_click(object sender, RoutedEventArgs e)
        {
            AbrirArquivoSeguro(ObterCaminhoArquivoAtual());
        }

        private void exportar_dxf_click(object sender, RoutedEventArgs e)
        {
            if (DxfCarregado == null) return;

            var sfd = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "Arquivo DXF (*.dxf)|*.dxf",
                DefaultExt = ".dxf",
                FileName = "desenho.dxf"
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    DxfCarregado.Save(sfd.FileName);
                    ArquivoCarregado = sfd.FileName;
                    AtualizarBotoesDXF(true);
                    MessageBox.Show("Arquivo exportado com sucesso!", "Exportar DXF", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Erro ao salvar arquivo DXF:\n" + ex.Message, "Erro", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        public void ZoomExtend()
        {
            if (Mouse.OverrideCursor != null)
            {
                Mouse.OverrideCursor = null;
            }

            GarantirCameraOrtografica(this.viewPort3D);
            GarantirCameraOrtografica(this.viewPort2D);
            SetView2D();

            // Cancela qualquer anima??o de zoom em andamento
            _est2D.Resetar();
            _est3D.Resetar();

            // FindBounds percorre todos os filhos: calcula uma ?nica vez e reaproveita no ZoomExtents
            AtualizarBounds();

            if (!_est3D.Bounds.IsEmpty)
                this.viewPort3D.ZoomExtents(_est3D.Bounds, 0);
            else if (this.viewPort3D.Children.Count > 0)
                this.viewPort3D.ZoomExtents(0);

            if (!_est2D.Bounds.IsEmpty)
                this.viewPort2D.ZoomExtents(_est2D.Bounds, 0);
            else if (this.viewPort2D.Children.Count > 0)
                this.viewPort2D.ZoomExtents(0);

            AjustarEscalaCamera(this.viewPort2D, this.FatorAproximacao);
            AjustarEscalaCamera(this.viewPort3D, this.FatorAproximacao);

            if (this.viewPort2D?.Camera is OrthographicCamera ortho2D)
            {
                _est2D.LarguraBase = ortho2D.Width > 0 ? ortho2D.Width : 100;
                double diag2D = !_est2D.Bounds.IsEmpty
                    ? Math.Sqrt(_est2D.Bounds.SizeX * _est2D.Bounds.SizeX + _est2D.Bounds.SizeY * _est2D.Bounds.SizeY + _est2D.Bounds.SizeZ * _est2D.Bounds.SizeZ)
                    : 10000;
                double alcance2D = Math.Max(Math.Max(diag2D * 10.0, ortho2D.Width * 10.0), 100000.0);
                ortho2D.NearPlaneDistance = -alcance2D;
                ortho2D.FarPlaneDistance = alcance2D;
            }

            if (this.viewPort3D?.Camera is OrthographicCamera ortho3D)
            {
                _est3D.LarguraBase = ortho3D.Width > 0 ? ortho3D.Width : 10;
                double diag = !_est3D.Bounds.IsEmpty
                    ? Math.Sqrt(_est3D.Bounds.SizeX * _est3D.Bounds.SizeX + _est3D.Bounds.SizeY * _est3D.Bounds.SizeY + _est3D.Bounds.SizeZ * _est3D.Bounds.SizeZ)
                    : 100;
                double alcance = Math.Max(diag * 8.0, 2.0);
                ortho3D.NearPlaneDistance = -alcance;
                ortho3D.FarPlaneDistance = alcance;
            }

            _isInitializedZoom = true;
        }

        private void AjustarEscalaCamera(HelixViewport3D viewport, double fatorAproximacao)
        {
            if (viewport?.Camera is OrthographicCamera orthoCam)
            {
                orthoCam.Width *= fatorAproximacao;
            }
        }

                private void AtualizarCorte3D(ReadCAM camAtual)
        {
            if (painel_corte_3d == null || bd_corte_3d == null || canvas_corte_3d == null) return;
            if (camAtual == null)
            {
                painel_corte_3d.Visibility = Visibility.Collapsed;
                canvas_corte_3d.Children.Clear();
                return;
            }
            painel_corte_3d.Visibility = Visibility.Visible;
            bool mostrar = bt_corte_3d != null && bt_corte_3d.IsChecked == true;
            bd_corte_3d.Visibility = mostrar ? Visibility.Visible : Visibility.Collapsed;
            if (mostrar)
            {
                CAMDesenho2DCanvas.DesenharCorteCompacto(canvas_corte_3d, camAtual);
            }
        }

        private void bt_corte_3d_Click(object sender, RoutedEventArgs e)
        {
            AtualizarCorte3D(this.MVC?.CAM);
        }

        private void bt_corte_2d_Click(object sender, RoutedEventArgs e)
        {
            _mostrarColunaDetalhes2D = bt_corte_2d != null && bt_corte_2d.IsChecked == true;
            var camAtual = this.MVC?.CAM;
            if (camAtual != null && canvas_cam_2d != null)
            {
                RedesenharCam2DAtual();
            }
        }

        private void bt_vistas_3d_click(object sender, RoutedEventArgs e)
        {
            var bt = sender as Button;
            if (bt?.ContextMenu != null)
            {
                bt.ContextMenu.PlacementTarget = bt;
                bt.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;
                bt.ContextMenu.IsOpen = true;
            }
        }

        private void iso(object sender, RoutedEventArgs e)
        {
            Isometric();
            ZoomExtend();
        }

        public void Isometric()
        {
            ControleCamera.Setar(this.viewPort3D, ControleCamera.eCameraViews.Isometric_PPP, 0);
        }

        public void Top()
        {
            ControleCamera.Setar(this.viewPort3D, ControleCamera.eCameraViews.Top, 0);
        }

        public void Bottom()
        {
            ControleCamera.Setar(this.viewPort3D, ControleCamera.eCameraViews.Bottom, 0);
        }

        public void Left()
        {
            ControleCamera.Setar(this.viewPort3D, ControleCamera.eCameraViews.Left, 0);
        }

        public void Right()
        {
            ControleCamera.Setar(this.viewPort3D, ControleCamera.eCameraViews.Right, 0);
        }

        public void Back()
        {
            ControleCamera.Setar(this.viewPort3D, ControleCamera.eCameraViews.Back, 0);
        }

        private void top_click(object sender, RoutedEventArgs e) { Top(); ZoomExtend(); }
        private void bottom_click(object sender, RoutedEventArgs e) { Bottom(); ZoomExtend(); }
        private void front_click(object sender, RoutedEventArgs e)
        {
            if (this.viewPort3D.Camera is ProjectionCamera cam)
            {
                cam.LookDirection = new Vector3D(0, 1, 0);
                cam.UpDirection = new Vector3D(0, 0, 1);
            }
            ZoomExtend();
        }
        private void back_click(object sender, RoutedEventArgs e) { Back(); ZoomExtend(); }
        private void left_click(object sender, RoutedEventArgs e) { Left(); ZoomExtend(); }
        private void right_click(object sender, RoutedEventArgs e) { Right(); ZoomExtend(); }

        private readonly OpcoesRenderizacao3D _opcoesRender3D = new OpcoesRenderizacao3D();
        private System.Windows.Media.Media3D.ModelVisual3D _ucsIconVisual3D;

        private void viewPort3D_CameraChanged(object sender, RoutedEventArgs e)
        {
            if (_ucsIconVisual3D != null && this.viewPort3D != null)
                UcsIcon3D.AtualizarEscala(_ucsIconVisual3D, this.viewPort3D.Camera as ProjectionCamera);
        }

        private void AtualizarUcsIcon3D()
        {
            if (this.viewPort3D == null) return;
            if (_ucsIconVisual3D != null)
            {
                try { this.viewPort3D.Children.Remove(_ucsIconVisual3D); } catch { }
                _ucsIconVisual3D = null;
            }
            if (!_opcoesRender3D.MostrarUcs) return;

            _ucsIconVisual3D = UcsIcon3D.Criar(1.0);
            UcsIcon3D.AtualizarEscala(_ucsIconVisual3D, this.viewPort3D.Camera as ProjectionCamera);
            this.viewPort3D.Children.Add(_ucsIconVisual3D);
        }

        private void AplicarOpcoesViewport3D()
        {
            if (this.viewPort3D == null) return;
            this.viewPort3D.ShowFrameRate = _opcoesRender3D.MostrarFps;
            this.viewPort3D.ShowCoordinateSystem = _opcoesRender3D.MostrarUcsHelix;
            this.viewPort3D.ShowViewCube = _opcoesRender3D.MostrarViewCube;
            RenderOptions.SetEdgeMode(this.viewPort3D, _opcoesRender3D.ModoAltaVelocidade ? EdgeMode.Aliased : EdgeMode.Unspecified);

            bool ehPerspAtual = this.viewPort3D.Camera is PerspectiveCamera;
            if (_opcoesRender3D.CameraPerspectiva != ehPerspAtual)
            {
                var camAtual = this.viewPort3D.Camera as ProjectionCamera;
                if (_opcoesRender3D.CameraPerspectiva)
                {
                    var pcam = new PerspectiveCamera
                    {
                        FieldOfView = 45,
                        NearPlaneDistance = 0.015,
                        FarPlaneDistance = 1500
                    };
                    if (camAtual != null)
                    {
                        pcam.Position = camAtual.Position;
                        pcam.LookDirection = camAtual.LookDirection;
                        pcam.UpDirection = camAtual.UpDirection;
                    }
                    this.viewPort3D.Camera = pcam;
                }
                else
                {
                    var ocam = new OrthographicCamera
                    {
                        NearPlaneDistance = -50,
                        FarPlaneDistance = 50,
                        Width = 10
                    };
                    if (camAtual != null)
                    {
                        ocam.Position = camAtual.Position;
                        ocam.LookDirection = camAtual.LookDirection;
                        ocam.UpDirection = camAtual.UpDirection;
                    }
                    this.viewPort3D.Camera = ocam;
                }
                ZoomExtend();
            }
        }

        private void ReRenderizarModelo3D()
        {
            if (_modeloIfcAtual == null || this.viewPort3D == null) return;
            Render2d.LimparViewport(this.viewPort3D);
            this.viewPort3D.Children.Add(Gera3d.Luz());
            RenderIFC.Renderizar(this.viewPort3D, _modeloIfcAtual, _opcoesRender3D);
            RenderizarGrid3D(this.viewPort3D, _modeloIfcAtual);
            AtualizarUcsIcon3D();
            AplicarOpcoesViewport3D();
        }

        private void opcoes_click(object sender, RoutedEventArgs e)
        {
            AbrirOpcoesVisualizador(false);
        }

        private void opcoes_2d_click(object sender, RoutedEventArgs e)
        {
            AbrirOpcoesVisualizador(true);
        }

        private void AbrirOpcoesVisualizador(bool abrirNaAbaLayers)
        {
            try
            {
                bool temModelo3D = _modeloIfcAtual != null;
                List<LayersWindow.ItemLayer> itensLayers = null;
                string tituloLayers = "Layers";
                Action<List<LayersWindow.ItemLayer>> aoAplicarLayers = null;

                if (_modeloIfcAtual != null)
                {
                    itensLayers = LayersWindow.CriarItensIFC(_modeloIfcAtual);
                    tituloLayers = LayersWindow.TemLayersCadIFC(_modeloIfcAtual) ? "Layers (CAD)" : "Layers (Por Tipo)";
                    aoAplicarLayers = lista =>
                    {
                        LayersWindow.AplicarLayersNoModelo(_modeloIfcAtual, lista);
                        ReRenderizarModelo3D();
                    };
                }
                else if (_docDwgAtual != null)
                {
                    itensLayers = LayersWindow.CriarItensDwgDireto(_docDwgAtual);
                    tituloLayers = "Layers DWG";
                    aoAplicarLayers = lista =>
                    {
                        LayersWindow.AplicarLayersDwgDireto(_docDwgAtual, lista);
                        SelecionarLayoutDXF(_layoutDxfAtivo);
                    };
                }
                else if (this.DxfCarregado != null)
                {
                    itensLayers = LayersWindow.CriarItensDXF(this.DxfCarregado);
                    tituloLayers = "Layers DXF";
                    aoAplicarLayers = lista =>
                    {
                        var mapa = lista.ToDictionary(x => x.Chave, x => x.Visivel, StringComparer.OrdinalIgnoreCase);
                        foreach (var lay in this.DxfCarregado.Layers)
                        {
                            if (lay != null && mapa.TryGetValue(lay.Name, out bool v))
                                lay.IsVisible = v;
                        }
                        Render2dLayouts.RenderizarLayout(this.DxfCarregado, this.viewPort2D, _layoutDxfAtivo);
                    };
                }

                var win = new OpcoesVisualizadorWindow(
                    _opcoesRender3D,
                    temModelo3D,
                    itensLayers,
                    tituloLayers,
                    novas =>
                    {
                        bool mudouMalha =
                            _opcoesRender3D.Modo != novas.Modo ||
                            _opcoesRender3D.MostrarArestas != novas.MostrarArestas ||
                            Math.Abs(_opcoesRender3D.Opacidade - novas.Opacidade) > 0.001 ||
                            _opcoesRender3D.RenderizarDoisLados != novas.RenderizarDoisLados ||
                            Math.Abs(_opcoesRender3D.EspessuraArestas - novas.EspessuraArestas) > 0.001;

                        _opcoesRender3D.Modo = novas.Modo;
                        _opcoesRender3D.MostrarArestas = novas.MostrarArestas;
                        _opcoesRender3D.Opacidade = novas.Opacidade;
                        _opcoesRender3D.RenderizarDoisLados = novas.RenderizarDoisLados;
                        _opcoesRender3D.ModoAltaVelocidade = novas.ModoAltaVelocidade;
                        _opcoesRender3D.CameraPerspectiva = novas.CameraPerspectiva;
                        _opcoesRender3D.MostrarUcs = novas.MostrarUcs;
                        _opcoesRender3D.MostrarUcsHelix = novas.MostrarUcsHelix;
                        _opcoesRender3D.MostrarViewCube = novas.MostrarViewCube;
                        _opcoesRender3D.MostrarFps = novas.MostrarFps;
                        _opcoesRender3D.EspessuraArestas = novas.EspessuraArestas;

                        if (mudouMalha)
                        {
                            ReRenderizarModelo3D();
                        }
                        else
                        {
                            AtualizarUcsIcon3D();
                            AplicarOpcoesViewport3D();
                        }
                    },
                    aoAplicarLayers,
                    abrirNaAbaLayers);

                win.Owner = Window.GetWindow(this);
                win.ShowDialog();
            }
            catch (Exception ex)
            {
                ex.Alerta();
            }
        }

        public void OcultarBotaoTelaCheia()
        {
            if (bt_tela_cheia != null) bt_tela_cheia.Visibility = Visibility.Collapsed;
        }

        private void abrir_tela_cheia_click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Quando estiver em modo 2D (DWG 2D, DXF 2D ou aba 2D ativa), abre o proprio CAMViewer maximizado sem o botao tela cheia
                string extArq = !string.IsNullOrWhiteSpace(ArquivoCarregado) ? Path.GetExtension(ArquivoCarregado).ToUpperInvariant() : "";
                bool emModo2D = this.Aba2DSelecionada
                    || DxfCarregado != null
                    || (_docDwgAtual != null && _modeloIfcAtual == null && !_suporta3DAtual);

                if (!emModo2D && (_modeloIfcAtual != null || extArq == ".IFC" || extArq == ".DWG"))
                {
                    var winIfc = new IfcViewerWindow();
                    winIfc.DefinirSomenteLeitura(true);
                    winIfc.Show();
                    if (_modeloIfcAtual != null)
                        winIfc.AbrirModelo(_modeloIfcAtual, ArquivoCarregado);
                    else
                        winIfc.Abrir(ArquivoCarregado);
                    if (this.MVC?.CAM != null)
                        winIfc.DefinirCam2D(this.MVC.CAM, Aba2DSelecionada);
                    return;
                }

                var viewer = new CAMViewer();
                viewer.OcultarBotaoTelaCheia();

                string titulo = !string.IsNullOrWhiteSpace(ArquivoCarregado)
                    ? Path.GetFileName(ArquivoCarregado)
                    : (this.MVC.CAM != null ? (this.MVC.CAM.Nome ?? "Visualizador CAM") : "Visualizador");

                var win = new Window
                {
                    Title = "Visualizador - " + titulo,
                    Content = viewer,
                    WindowState = WindowState.Maximized,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen,
                    Width = 1280,
                    Height = 800
                };

                bool aba2DAtiva = this.Aba2DSelecionada;
                bool modoPlan = _modoPlanificado;
                string layoutAtual = _layoutDxfAtivo;
                var camAtual = this.MVC.CAM;
                var dxfAtual = this.DxfCarregado;
                var docDwgAtual = _docDwgAtual;
                var vistasTecno2DAtual = _vistasTecno2DAtual;
                var ifcAtual = _modeloIfcAtual;
                string arqAtual = this.ArquivoCarregado;

                win.Loaded += (s, args) =>
                {
                    viewer.OcultarBotaoTelaCheia();
                    viewer.ArquivoCarregado = arqAtual;
                    if (camAtual != null)
                    {
                        viewer.Abrir(camAtual, true);
                        if (modoPlan)
                        {
                            viewer._modoPlanificado = true;
                            viewer._zoomPendente = true;
                            viewer.Recarregar();
                        }
                        if (aba2DAtiva)
                        {
                            viewer.SelecionarAba2D(true);
                        }
                    }
                    else if (docDwgAtual != null)
                    {
                        string layAlvo = string.IsNullOrWhiteSpace(layoutAtual) ? "Model" : layoutAtual;
                        var resLay = RenderACadSharp.CarregarLayoutDwgDireto(docDwgAtual, layAlvo, null, default(CancellationToken), vistasTecno2DAtual);
                        if (resLay != null)
                        {
                            viewer.AbrirDwgDireto(resLay, arqAtual, true);
                        }
                    }
                    else if (ifcAtual != null)
                    {
                        viewer.AbrirModeloIFC(ifcAtual, arqAtual, true);
                    }
                    else if (dxfAtual != null)
                    {
                        viewer.Abrir(dxfAtual, true);
                        if (!string.IsNullOrWhiteSpace(layoutAtual))
                        {
                            viewer.SelecionarLayoutDXF(layoutAtual);
                        }
                    }
                    else if (!string.IsNullOrWhiteSpace(arqAtual))
                    {
                        viewer.Abrir(arqAtual, true);
                    }
                };

                win.Show();
            }
            catch (Exception ex)
            {
                ex.Log();
            }
        }

        private void abrir(object sender, RoutedEventArgs e)
        {
            if (MVC.CAM == null) { return; }

            if (!MVC.CAM.Arquivo.Exists())
            {
                var dest = $"{Cfg.Init.DIR_APPDATA_TEMP}{MVC.CAM.Nome}.CAM";
                MVC.CAM.Salvar(dest);
                AbrirArquivoSeguro(dest);
            }
            else
            {
                AbrirArquivoSeguro(MVC.CAM.Arquivo);
            }
        }

        private void AtualizarBarraLayoutsDXF(List<DxfLayoutInfo> layouts, string layoutAtivo)
        {
            if (bd_layouts_dxf == null || painel_layouts_dxf == null) return;
            painel_layouts_dxf.Children.Clear();

            if (layouts == null || !layouts.Any(l => l.EhPaperSpace))
            {
                bd_layouts_dxf.Visibility = Visibility.Collapsed;
                return;
            }

            foreach (var lay in layouts)
            {
                bool ativo = string.Equals(lay.Nome, layoutAtivo, StringComparison.OrdinalIgnoreCase);

                var tpl = new ControlTemplate(typeof(Button));
                var bdFactory = new FrameworkElementFactory(typeof(Border));
                bdFactory.SetValue(Border.BackgroundProperty, ativo
                    ? new SolidColorBrush(Color.FromRgb(45, 55, 72))
                    : new SolidColorBrush(Color.FromRgb(26, 32, 44)));
                bdFactory.SetValue(Border.BorderBrushProperty, ativo
                    ? new SolidColorBrush(Color.FromRgb(56, 189, 248))
                    : new SolidColorBrush(Color.FromRgb(51, 65, 85)));
                bdFactory.SetValue(Border.BorderThicknessProperty, ativo ? new Thickness(1, 2, 1, 0) : new Thickness(1, 0, 1, 1));
                bdFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(0, 0, 3, 3));
                bdFactory.SetValue(Border.PaddingProperty, new Thickness(8, 2, 8, 2));
                var cpFactory = new FrameworkElementFactory(typeof(ContentPresenter));
                cpFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
                cpFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
                bdFactory.AppendChild(cpFactory);
                tpl.VisualTree = bdFactory;

                var bt = new Button
                {
                    Content = lay.Rotulo,
                    Tag = lay.Nome,
                    ToolTip = lay.Dica,
                    Template = tpl,
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Margin = new Thickness(0, 0, 2, 0),
                    Foreground = ativo ? Brushes.White : new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                    FontWeight = ativo ? FontWeights.SemiBold : FontWeights.Normal,
                    FontSize = 10.5
                };
                bt.Click += (s, e) =>
                {
                    var nome = (s as Button)?.Tag as string;
                    if (!string.IsNullOrEmpty(nome))
                    {
                        SelecionarLayoutDXF(nome);
                    }
                };
                painel_layouts_dxf.Children.Add(bt);
            }
            bd_layouts_dxf.Visibility = Visibility.Visible;
        }

        private void AtualizarBarraLayoutsDwgDireto(List<string> layouts, string layoutAtivo)
        {
            var infos = (layouts ?? new List<string> { "Model" })
                .Select(n => new DxfLayoutInfo { Nome = n, EhPaperSpace = !string.Equals(n, "Model", StringComparison.OrdinalIgnoreCase) }).ToList();
            AtualizarBarraLayoutsDXF(infos, layoutAtivo);
        }

                private async void AtualizarBarraLayoutsTecnoMetalAsync(string caminho, int seq, CancellationToken token)
        {
            try
            {
                var doc = await Task.Run(() =>
                {
                    token.ThrowIfCancellationRequested();
                    string copia = CacheArquivoPreview.ObterCopiaTemporaria(caminho);
                    if (string.IsNullOrWhiteSpace(copia) || !File.Exists(copia)) return null;
                    using (var fs = new FileStream(copia, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var reader = new ACadSharp.IO.DwgReader(fs))
                        return reader.Read();
                }, token);

                if (token.IsCancellationRequested || seq != Volatile.Read(ref _carregamentoSeq) || doc == null) return;
                _docDwgAtual = doc;
                var layouts = RenderACadSharp.ObterNomesLayouts(doc);
                _layoutDxfAtivo = "Model";
                AtualizarBarraLayoutsDwgDireto(layouts, _layoutDxfAtivo);
            }
            catch { }
        }

        private void SelecionarLayoutDXF(string nomeLayout)
        {
            bool ehModel = string.Equals(nomeLayout, "Model", StringComparison.OrdinalIgnoreCase);

            // Se for modelo 3D TecnoMetal voltando para a aba Model, restaura o 3D TecnoMetal
            if (ehModel && _modeloTecnoAtual != null && _modeloIfcAtual != null && this.DxfCarregado == null)
            {
                _layoutDxfAtivo = "Model";
                var layouts = _docDwgAtual != null ? RenderACadSharp.ObterNomesLayouts(_docDwgAtual) : new List<string> { "Model" };
                AbrirModeloIFC(_modeloIfcAtual, ArquivoCarregado, true, _modeloTecnoAtual.VistaAtiva);
                AtualizarBarraLayoutsDwgDireto(layouts, _layoutDxfAtivo);
                return;
            }

            if (_docDwgAtual != null && this.DxfCarregado == null)
            {
                _layoutDxfAtivo = nomeLayout;
                var resLay = RenderACadSharp.CarregarLayoutDwgDireto(_docDwgAtual, nomeLayout, null, default(CancellationToken), _vistasTecno2DAtual);
                if (resLay == null) return;

                // AbrirDwgDireto decide 3D (Model 3D) vs 2D Top travado (Layout PaperSpace ou Model 2D)
                AbrirDwgDireto(resLay, ArquivoCarregado, true);
                return;
            }

            if (this.DxfCarregado == null) return;
            _layoutDxfAtivo = nomeLayout;
            Render2dLayouts.RenderizarLayout(this.DxfCarregado, this.viewPort2D, nomeLayout);
            AtualizarBarraLayoutsDXF(Render2dLayouts.ObterLayouts(this.DxfCarregado), _layoutDxfAtivo);
            if (!ehModel) Set2D();
            _isInitializedZoom = false;
            ZoomExtend();
        }

        private void canvas_cam_2d_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (this.MVC.CAM != null && grid_cam_2d_visual != null && grid_cam_2d_visual.Visibility == Visibility.Visible)
            {
                RedesenharCam2DAtual();
            }
        }

        private void viewport2D_SizeChanged(object sender, SizeChangedEventArgs e) { }
        private void viewport_SizeChanged(object sender, SizeChangedEventArgs e) { }

        #region Medir / Cotar (Padrão IfcViewerWindow)

        private int _modoMedir = 0; // 0 = inativo, 1 = aguardando P1, 2 = aguardando P2
        private HelixViewport3D _medirViewport;
        private Point3D _pontoMedir1;
        private readonly List<Visual3D> _visuaisMedicao = new List<Visual3D>();
        private bool _snapEnd = true;
        private bool _snapMid = true;
        private bool _snapNear = false;
        private bool _medirOrtho = false;

        private void medir_click(object sender, RoutedEventArgs e)
        {
            if (_modoMedir > 0)
            {
                LimparMedicoes();
                return;
            }

            bool aba2D = this.Aba2DSelecionada;
            _medirViewport = aba2D ? this.viewPort2D : this.viewPort3D;
            _modoMedir = 1;
            if (bt_medir_3d != null) bt_medir_3d.IsChecked = true;
            if (bt_medir_2d != null) bt_medir_2d.IsChecked = true;
            if (txt_medir_status != null) txt_medir_status.Text = "Medir 1/2 · 1º ponto";
            if (bd_medir_status != null) bd_medir_status.Visibility = Visibility.Visible;
        }

        private void snap_toggle_click(object sender, RoutedEventArgs e)
        {
            var tb = sender as System.Windows.Controls.Primitives.ToggleButton;
            if (tb == null) return;
            bool val = tb.IsChecked == true;
            if (ReferenceEquals(tb, ck_snap_end)) _snapEnd = val;
            else if (ReferenceEquals(tb, ck_snap_mid)) _snapMid = val;
            else if (ReferenceEquals(tb, ck_snap_near)) _snapNear = val;
        }

        private void ortho_toggle_click(object sender, RoutedEventArgs e)
        {
            var tb = sender as System.Windows.Controls.Primitives.ToggleButton;
            if (tb == null) return;
            _medirOrtho = tb.IsChecked == true;
        }

        private void limpar_medir_click(object sender, RoutedEventArgs e)
        {
            LimparMedicoes();
        }

        private void CAMViewer_PreviewKeyDown_Medir(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && (_modoMedir > 0 || _visuaisMedicao.Count > 0))
            {
                LimparMedicoes();
                e.Handled = true;
            }
        }

        private void LimparVisuaisMedicao()
        {
            foreach (var v in _visuaisMedicao)
            {
                try { this.viewPort2D?.Children.Remove(v); } catch { }
                try { this.viewPort3D?.Children.Remove(v); } catch { }
            }
            _visuaisMedicao.Clear();
        }

        private void LimparMedicoes()
        {
            LimparVisuaisMedicao();
            OcultarIndicadorSnap();
            _modoMedir = 0;
            _medirViewport = null;
            if (bt_medir_3d != null) bt_medir_3d.IsChecked = false;
            if (bt_medir_2d != null) bt_medir_2d.IsChecked = false;
            if (bd_medir_status != null) bd_medir_status.Visibility = Visibility.Collapsed;
        }

        private void OcultarIndicadorSnap()
        {
            if (marcador_snap != null) marcador_snap.Visibility = Visibility.Collapsed;
            if (tag_snap != null) tag_snap.Visibility = Visibility.Collapsed;
        }

        private void OcultarPreviewCota()
        {
            if (linha_preview_cota != null) linha_preview_cota.Visibility = Visibility.Collapsed;
            if (tag_preview_cota != null) tag_preview_cota.Visibility = Visibility.Collapsed;
        }

        private void ViewPort_PreviewMouseMove_Medir(object sender, MouseEventArgs e)
        {
            if (_modoMedir <= 0)
            {
                OcultarIndicadorSnap();
                OcultarPreviewCota();
                return;
            }
            var vp = sender as HelixViewport3D;
            if (vp == null || vp.Viewport == null || canvas_snap_overlay == null) return;

            var ptMouse = e.GetPosition(vp.Viewport);
            Point3D ptSnap;
            string tipo;
            Point pt2D;
            bool temSnap = TentarCalcularSnap(vp, ptMouse, out ptSnap, out tipo, out pt2D);
            if (temSnap)
            {
                var ptCanvas = vp.Viewport.TranslatePoint(pt2D, canvas_snap_overlay);
                if (tipo == "END")
                {
                    marcador_snap.Stroke = new SolidColorBrush(Color.FromRgb(34, 197, 94));
                    marcador_snap.Fill = new SolidColorBrush(Color.FromArgb(60, 34, 197, 94));
                    marcador_snap.Data = Geometry.Parse("M 0,0 L 12,0 L 12,12 L 0,12 Z");
                }
                else if (tipo == "MID")
                {
                    marcador_snap.Stroke = new SolidColorBrush(Color.FromRgb(6, 182, 212));
                    marcador_snap.Fill = new SolidColorBrush(Color.FromArgb(60, 6, 182, 212));
                    marcador_snap.Data = Geometry.Parse("M 6,0 L 12,12 L 0,12 Z");
                }
                else
                {
                    marcador_snap.Stroke = new SolidColorBrush(Color.FromRgb(234, 179, 8));
                    marcador_snap.Fill = new SolidColorBrush(Color.FromArgb(60, 234, 179, 8));
                    marcador_snap.Data = Geometry.Parse("M 0,0 L 12,0 L 0,12 L 12,12 Z");
                }

                Canvas.SetLeft(marcador_snap, ptCanvas.X - 7);
                Canvas.SetTop(marcador_snap, ptCanvas.Y - 7);
                marcador_snap.Visibility = Visibility.Visible;

                txt_tag_snap.Text = tipo;
                Canvas.SetLeft(tag_snap, ptCanvas.X + 10);
                Canvas.SetTop(tag_snap, ptCanvas.Y - 18);
                tag_snap.Visibility = Visibility.Visible;
            }
            else
            {
                OcultarIndicadorSnap();
            }

            if (_modoMedir == 2 && linha_preview_cota != null && tag_preview_cota != null)
            {
                Point3D p2Raw;
                if (temSnap)
                {
                    p2Raw = ptSnap;
                }
                else if (!TentarObterPontoLivre(vp, ptMouse, out p2Raw))
                {
                    OcultarPreviewCota();
                    return;
                }

                bool eh2D = ReferenceEquals(vp, this.viewPort2D);
                Point3D p2 = _medirOrtho ? AplicarOrtho(_pontoMedir1, p2Raw, eh2D) : p2Raw;
                var a2 = vp.Viewport.TranslatePoint(Viewport3DHelper.Point3DtoPoint2D(vp.Viewport, _pontoMedir1), canvas_snap_overlay);
                var b2 = vp.Viewport.TranslatePoint(Viewport3DHelper.Point3DtoPoint2D(vp.Viewport, p2), canvas_snap_overlay);
                if (!double.IsNaN(a2.X) && !double.IsNaN(b2.X))
                {
                    linha_preview_cota.X1 = a2.X;
                    linha_preview_cota.Y1 = a2.Y;
                    linha_preview_cota.X2 = b2.X;
                    linha_preview_cota.Y2 = b2.Y;
                    linha_preview_cota.Visibility = Visibility.Visible;

                    double fatorMm = (!eh2D && (_modeloIfcAtual != null || _modeloTecnoAtual != null)) ? 1000.0 : 1.0;
                    double distMm = (p2 - _pontoMedir1).Length * fatorMm;
                    txt_preview_cota.Text = string.Format("L = {0:0.#} mm", distMm);
                    Canvas.SetLeft(tag_preview_cota, (a2.X + b2.X) * 0.5 + 6);
                    Canvas.SetTop(tag_preview_cota, (a2.Y + b2.Y) * 0.5 - 22);
                    tag_preview_cota.Visibility = Visibility.Visible;
                }
                else
                {
                    OcultarPreviewCota();
                }
            }
            else
            {
                OcultarPreviewCota();
            }
        }

        private static Point3D AplicarOrtho(Point3D p1, Point3D p2, bool apenasXY)
        {
            double dx = Math.Abs(p2.X - p1.X);
            double dy = Math.Abs(p2.Y - p1.Y);
            double dz = apenasXY ? 0.0 : Math.Abs(p2.Z - p1.Z);

            if (dx >= dy && dx >= dz)
                return new Point3D(p2.X, p1.Y, apenasXY ? p2.Z : p1.Z);
            if (dy >= dx && dy >= dz)
                return new Point3D(p1.X, p2.Y, apenasXY ? p2.Z : p1.Z);
            return new Point3D(p1.X, p1.Y, p2.Z);
        }

        private void ViewPort_PreviewMouseLeftButtonDown_Medir(object sender, MouseButtonEventArgs e)
        {
            if (_modoMedir <= 0) return;
            var vp = sender as HelixViewport3D;
            if (vp == null) return;

            var ptMouse = e.GetPosition(vp.Viewport);
            Point3D pt3d;
            if (!TentarObterPontoMedicao(vp, ptMouse, out pt3d)) return;

            e.Handled = true;
            bool eh2D = ReferenceEquals(vp, this.viewPort2D);
            double fatorMm = (!eh2D && (_modeloIfcAtual != null || _modeloTecnoAtual != null))
                ? 1000.0
                : 1.0;

            if (_modoMedir == 1)
            {
                _medirViewport = vp;
                _pontoMedir1 = pt3d;
                _modoMedir = 2;
                if (txt_medir_status != null)
                {
                    txt_medir_status.Text = "Medir 2/2 · 2º ponto";
                }
                return;
            }

            var p1 = _pontoMedir1;
            var p2 = _medirOrtho ? AplicarOrtho(p1, pt3d, eh2D) : pt3d;

            // Mantém ativo para adicionar múltiplas cotas continuamente
            _modoMedir = 1;
            OcultarPreviewCota();

            double dx = (p2.X - p1.X) * fatorMm;
            double dy = (p2.Y - p1.Y) * fatorMm;
            double dz = (p2.Z - p1.Z) * fatorMm;
            double dist = Math.Sqrt(dx * dx + dy * dy + dz * dz);

            DesenharCotaVisual(vp, p1, p2, fatorMm, _visuaisMedicao);

            if (txt_medir_status != null)
            {
                string resumo = Math.Abs(dz) > 0.1
                    ? string.Format("L = {0:0.#} mm (dX={1:0.#} dY={2:0.#} dZ={3:0.#})", dist, dx, dy, dz)
                    : string.Format("L = {0:0.#} mm (dX={1:0.#} dY={2:0.#})", dist, dx, dy);
                txt_medir_status.Text = resumo;
            }
            if (bd_medir_status != null) bd_medir_status.Visibility = Visibility.Visible;
        }

        public static void DesenharCotaVisual(HelixViewport3D vp, Point3D p1, Point3D p2, double fatorMm, List<Visual3D> destino)
        {
            if (vp == null) return;
            var v = p2 - p1;
            double len = v.Length;
            double dx = v.X * fatorMm;
            double dy = v.Y * fatorMm;
            double dz = v.Z * fatorMm;
            double dist = Math.Sqrt(dx * dx + dy * dy + dz * dz);

            var pts = new Point3DCollection { p1, p2 };
            if (len > 1e-6)
            {
                var u = v / len;
                var up = Math.Abs(u.Z) < 0.9 ? new Vector3D(0, 0, 1) : new Vector3D(0, 1, 0);
                var n = Vector3D.CrossProduct(u, up);
                if (n.LengthSquared > 1e-9) n.Normalize();
                else n = new Vector3D(0, 1, 0);

                double setaLen = Math.Min(len * 0.08, Math.Max(len * 0.02, 120.0 / Math.Max(fatorMm, 1.0)));
                double tickHalf = setaLen * 0.85;
                double setaHalf = setaLen * 0.35;

                // Traços perpendiculares nas extremidades (estilo cota)
                pts.Add(p1 - n * tickHalf); pts.Add(p1 + n * tickHalf);
                pts.Add(p2 - n * tickHalf); pts.Add(p2 + n * tickHalf);

                // Setas nas extremidades
                pts.Add(p1); pts.Add(p1 + u * setaLen + n * setaHalf);
                pts.Add(p1); pts.Add(p1 + u * setaLen - n * setaHalf);
                pts.Add(p2); pts.Add(p2 - u * setaLen + n * setaHalf);
                pts.Add(p2); pts.Add(p2 - u * setaLen - n * setaHalf);
            }
            pts.Freeze();

            var linha = new LinesVisual3D { Points = pts, Color = Color.FromRgb(220, 38, 38), Thickness = 2.4 };
            vp.Children.Add(linha);
            destino?.Add(linha);

            var meio = new Point3D((p1.X + p2.X) * 0.5, (p1.Y + p2.Y) * 0.5, (p1.Z + p2.Z) * 0.5);
            string texto = Math.Abs(dz) > 0.1
                ? string.Format(" L = {0:0.#} mm (dX={1:0.#}, dY={2:0.#}, dZ={3:0.#}) ", dist, dx, dy, dz)
                : string.Format(" L = {0:0.#} mm (dX={1:0.#}, dY={2:0.#}) ", dist, dx, dy);
            var rotulo = new BillboardTextVisual3D
            {
                Text = texto,
                Position = meio,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                Background = new SolidColorBrush(Color.FromRgb(220, 38, 38)),
                Padding = new Thickness(5, 2, 5, 2),
                DepthOffset = 0.02
            };
            vp.Children.Add(rotulo);
            destino?.Add(rotulo);
        }

        private bool TentarObterPontoLivre(HelixViewport3D vp, Point ptMouse, out Point3D ponto)
        {
            ponto = new Point3D();
            var hits = Viewport3DHelper.FindHits(vp.Viewport, ptMouse);
            if (hits != null && hits.Count > 0)
            {
                ponto = hits[0].Position;
                return true;
            }
            var pt3 = Viewport3DHelper.UnProject(vp.Viewport, ptMouse);
            if (pt3.HasValue)
            {
                ponto = new Point3D(pt3.Value.X, pt3.Value.Y, 0);
                return true;
            }
            return false;
        }

        private bool TentarObterPontoMedicao(HelixViewport3D vp, Point ptMouse, out Point3D ponto)
        {
            string tipo;
            Point pt2D;
            if (TentarCalcularSnap(vp, ptMouse, out ponto, out tipo, out pt2D))
                return true;

            return TentarObterPontoLivre(vp, ptMouse, out ponto);
        }

        private bool TentarCalcularSnap(HelixViewport3D vp, Point ptMouse, out Point3D ponto, out string tipoSnap, out Point ponto2D)
        {
            ponto = new Point3D();
            tipoSnap = "";
            ponto2D = new Point();

            if (!_snapEnd && !_snapMid && !_snapNear) return false;
            if (vp == null || vp.Viewport == null) return false;

            double melhorDistPx = 18.0;
            bool achouSnap = false;
            Point3D melhorPt = new Point3D();
            string melhorTipo = "";
            Point melhor2D = new Point();

            Action<Point3D, Point3D> testarSegmento = (a3, b3) =>
            {
                var a2 = Viewport3DHelper.Point3DtoPoint2D(vp.Viewport, a3);
                var b2 = Viewport3DHelper.Point3DtoPoint2D(vp.Viewport, b3);
                if (double.IsNaN(a2.X) || double.IsNaN(b2.X)) return;

                if (_snapEnd)
                {
                    double da = (a2 - ptMouse).Length;
                    if (da < melhorDistPx) { melhorDistPx = da; melhorPt = a3; melhorTipo = "END"; melhor2D = a2; achouSnap = true; }
                    double db = (b2 - ptMouse).Length;
                    if (db < melhorDistPx) { melhorDistPx = db; melhorPt = b3; melhorTipo = "END"; melhor2D = b2; achouSnap = true; }
                }

                if (_snapMid)
                {
                    var m2 = new Point((a2.X + b2.X) * 0.5, (a2.Y + b2.Y) * 0.5);
                    double dm = (m2 - ptMouse).Length;
                    if (dm < melhorDistPx)
                    {
                        melhorDistPx = dm;
                        melhorPt = new Point3D((a3.X + b3.X) * 0.5, (a3.Y + b3.Y) * 0.5, (a3.Z + b3.Z) * 0.5);
                        melhorTipo = "MID";
                        melhor2D = m2;
                        achouSnap = true;
                    }
                }

                if (_snapNear && !achouSnap)
                {
                    Vector seg = b2 - a2;
                    double len2 = seg.LengthSquared;
                    if (len2 > 1e-6)
                    {
                        double t = ((ptMouse - a2) * seg) / len2;
                        if (t >= 0.0 && t <= 1.0)
                        {
                            var proj2 = a2 + seg * t;
                            double dn = (proj2 - ptMouse).Length;
                            if (dn < melhorDistPx)
                            {
                                melhorDistPx = dn;
                                melhorPt = new Point3D(
                                    a3.X + (b3.X - a3.X) * t,
                                    a3.Y + (b3.Y - a3.Y) * t,
                                    a3.Z + (b3.Z - a3.Z) * t);
                                melhorTipo = "NEAR";
                                melhor2D = proj2;
                                achouSnap = true;
                            }
                        }
                    }
                }
            };

            // 1) Linhas 2D/3D (LinhaVisual3D / LinesVisual3D)
            foreach (var child in vp.Children)
            {
                if (_visuaisMedicao.Contains(child)) continue;
                Point3DCollection pts = null;
                if (child is LinhaVisual3D lv) pts = lv.Points;
                else if (child is LinesVisual3D lvs) pts = lvs.Points;
                if (pts == null || pts.Count < 2) continue;

                for (int i = 0; i + 1 < pts.Count; i += 2)
                {
                    testarSegmento(pts[i], pts[i + 1]);
                }
            }

            // 2) Malhas 3D (IFC / DWG 3D / CAM 3D): testa arestas próximas do triângulo atingido
            var hits = Viewport3DHelper.FindHits(vp.Viewport, ptMouse);
            if (hits != null && hits.Count > 0)
            {
                var h = hits[0];
                if (h.Mesh != null && h.Mesh.Positions != null && h.Mesh.TriangleIndices != null)
                {
                    var pos = h.Mesh.Positions;
                    var idx = h.Mesh.TriangleIndices;
                    int maxTris = Math.Min(idx.Count / 3, 200);
                    // Testa o próprio triângulo do hit e vizinhos próximos
                    var hitPt = h.Position;
                    double maxDist3D = double.MaxValue;
                    for (int t = 0; t < idx.Count - 2; t += 3)
                    {
                        var p0 = pos[idx[t]];
                        if (t > maxTris * 3 && (p0 - hitPt).LengthSquared > maxDist3D) continue;
                        var p1 = pos[idx[t + 1]];
                        var p2 = pos[idx[t + 2]];
                        if ((p0 - hitPt).LengthSquared < 4.0 || (p1 - hitPt).LengthSquared < 4.0 || (p2 - hitPt).LengthSquared < 4.0)
                        {
                            testarSegmento(p0, p1);
                            testarSegmento(p1, p2);
                            testarSegmento(p2, p0);
                        }
                    }
                }
            }

            ponto = melhorPt;
            tipoSnap = melhorTipo;
            ponto2D = melhor2D;
            return achouSnap;
        }

        #endregion

        private void exp_dxf(object sender, RoutedEventArgs e)
        {
            if (this.MVC.CAM == null) return;

            var destino = "dxf".SalvarArquivo();
            if (destino != null && destino.Delete())
            {
                this.MVC.CAM.Formato.GetDxf().Save(destino);
                destino.Abrir();
            }
        }

        private async void exportar_ifc_click(object sender, RoutedEventArgs e)
        {
            try
            {
                string nomePadrao = !string.IsNullOrWhiteSpace(ArquivoCarregado)
                    ? Path.GetFileNameWithoutExtension(ArquivoCarregado)
                    : (this.MVC.CAM != null ? (this.MVC.CAM.Nome ?? "modelo_3d") : "modelo_3d");

                var sfd = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "Arquivo IFC (*.ifc)|*.ifc",
                    FileName = nomePadrao + ".ifc",
                    Title = "Exportar modelo 3D para IFC"
                };
                if (sfd.ShowDialog() != true) return;

                string destino = sfd.FileName;
                string motivoFalha = null;
                MostrarProgressoIFC(true, -1, "Exportando arquivo IFC...");

                if (_modeloTecnoAtual != null)
                {
                    var modeloLocal = _modeloTecnoAtual;
                    var opcoes = new OpcoesExportacaoIfc
                    {
                        NomeProjeto = nomePadrao,
                        IncluirChapas = true,
                        IncluirPerfis = true,
                        IncluirParafusos = true,
                        ApenasModelSpace = true,
                        CentralizarNaOrigem = false
                    };
                    await Task.Run(() => TecnoMetalIfcExportador.ExportarParaIfc(modeloLocal, destino, opcoes));
                }
                else if (!string.IsNullOrEmpty(_textoIfcAtual))
                {
                    File.WriteAllText(destino, _textoIfcAtual, System.Text.Encoding.UTF8);
                }
                else if (!string.IsNullOrEmpty(ArquivoCarregado) && ArquivoCarregado.EndsWith(".ifc", StringComparison.OrdinalIgnoreCase) && File.Exists(ArquivoCarregado))
                {
                    File.Copy(ArquivoCarregado, destino, true);
                }
                else if (this.MVC.CAM != null)
                {
                    string textoCamIfc = this.MVC.CAM.GerarTextoIFC(_modoPlanificado);
                    if (!string.IsNullOrEmpty(textoCamIfc))
                        File.WriteAllText(destino, textoCamIfc, System.Text.Encoding.UTF8);
                    else
                        motivoFalha = "O CAM nao gerou geometria IFC.";
                }
                else if (!string.IsNullOrEmpty(ArquivoCarregado) && ArquivoCarregado.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase) && File.Exists(ArquivoCarregado))
                {
                    // DWG generico (sem TecnoMetal): converte as malhas 3D (3DFACE / PolyfaceMesh / Mesh)
                    string arqDwg = ArquivoCarregado;
                    var resMalha = await Task.Run(() => DwgMalhaIfcExportador.ExportarParaIfc(arqDwg, destino, (atual, total, msg) =>
                    {
                        Dispatcher.BeginInvoke(new Action(() => MostrarProgressoIFC(true, atual, msg)));
                    }));
                    if (resMalha == null || !resMalha.Sucesso)
                        motivoFalha = "O DWG nao possui pecas TecnoMetal nem malhas 3D (3DFACE / PolyfaceMesh / Mesh) para converter em IFC."
                            + (resMalha != null && resMalha.Erros.Count > 0 ? "\n\n" + string.Join("\n", resMalha.Erros) : "");
                }
                else
                {
                    motivoFalha = "Nenhum modelo 3D carregado para exportar.";
                }

                MostrarProgressoIFC(false, 0, "");
                if (motivoFalha == null && File.Exists(destino))
                    AbrirArquivoSeguro(destino);
                else
                    MessageBox.Show(motivoFalha ?? "O arquivo IFC nao foi gerado.", "Exportar IFC", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MostrarProgressoIFC(false, 0, "");
                ex.Log(descricao: "CAMViewer.exportar_ifc_click");
                MessageBox.Show("Erro ao exportar IFC: " + ex.Message, "Exportar IFC", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void exportar_dxf3d_click(object sender, RoutedEventArgs e)
        {
            try
            {
                string nomePadrao = !string.IsNullOrWhiteSpace(ArquivoCarregado)
                    ? Path.GetFileNameWithoutExtension(ArquivoCarregado)
                    : (this.MVC.CAM != null ? (this.MVC.CAM.Nome ?? "modelo_3d") : "modelo_3d");

                var sfd = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "Arquivo DXF 3D (*.dxf)|*.dxf",
                    FileName = nomePadrao + "_3D.dxf",
                    Title = "Exportar modelo 3D para DXF 3D (3DFACE)"
                };
                if (sfd.ShowDialog() != true) return;

                string destino = sfd.FileName;
                MostrarProgressoIFC(true, -1, "Exportando DXF 3D...");

                if (_modeloIfcAtual != null && _modeloIfcAtual.Elementos.Count > 0)
                {
                    var modeloIfcLocal = _modeloIfcAtual;
                    await Task.Run(() => TecnoMetalDxf3DExportador.ExportarModeloIfcParaDxf3D(modeloIfcLocal, destino));
                }
                else if (this.MVC.CAM != null)
                {
                    var camLocal = this.MVC.CAM;
                    await Task.Run(() => camLocal.Formato.GetDxf().Save(destino));
                }

                MostrarProgressoIFC(false, 0, "");
                if (File.Exists(destino))
                    AbrirArquivoSeguro(destino);
            }
            catch (Exception ex)
            {
                MostrarProgressoIFC(false, 0, "");
                ex.Log(descricao: "CAMViewer.exportar_dxf3d_click");
                MessageBox.Show("Erro ao exportar DXF 3D: " + ex.Message, "Exportar DXF 3D", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CAMViewer_Loaded(object sender, RoutedEventArgs e)
        {
            if (bt_corte_2d != null) bt_corte_2d.IsChecked = _mostrarColunaDetalhes2D;
            // Reativa o monitoramento caso o controle seja descarregado e carregado de novo (troca de aba, por exemplo)
            IniciarMonitoramento();

            this.Dispatcher.BeginInvoke(new System.Action(() =>
            {
                this.ZoomExtend();
            }), System.Windows.Threading.DispatcherPriority.ContextIdle);
        }
    }

    public class CAMViewerMVC : Notificar
    {
        private ReadCAM _CAM { get; set; }
        public ReadCAM CAM
        {
            get => _CAM;
            set { _CAM = value; NotifyPropertyChanged(); }
        }
        public CAMViewerMVC() { }
    }
}
