// Widget de horario para el escritorio de Windows 11.
// Se compila con el csc.exe de .NET Framework (C# 5), ver compilar.ps1.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ellipse = System.Windows.Shapes.Ellipse;
using Rectangle = System.Windows.Shapes.Rectangle;
using System.Windows.Threading;
using Microsoft.Win32;
using WF = System.Windows.Forms;
using SD = System.Drawing;

[assembly: AssemblyTitle("Horario Widget")]
[assembly: AssemblyProduct("Horario Widget")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace HorarioWidget
{
    using Dict = Dictionary<string, object>;

    static class Program
    {
        public static string DirDatos;
        public static bool ModoPrueba;
        static DateTime? ahoraSimulado;
        static readonly Stopwatch reloj = Stopwatch.StartNew();
        public static Application App;

        public static DateTime Ahora()
        {
            return ahoraSimulado.HasValue ? ahoraSimulado.Value + reloj.Elapsed : DateTime.Now;
        }

        [STAThread]
        static int Main(string[] args)
        {
            DirDatos = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HorarioWidget");
            string volcar = null;
            for (int i = 0; i + 1 < args.Length; i += 2)
            {
                if (args[i] == "--fecha") ahoraSimulado = DateTime.Parse(args[i + 1]);
                else if (args[i] == "--datos") { DirDatos = args[i + 1]; ModoPrueba = true; }
                else if (args[i] == "--volcar") volcar = args[i + 1];
            }
            Directory.CreateDirectory(DirDatos);

            if (volcar != null) return Volcar(volcar);

            bool nuevo;
            using (var mutex = new Mutex(true, ModoPrueba ? "HorarioWidget_Prueba" : "HorarioWidget_Unico", out nuevo))
            {
                if (!nuevo) return 0;
                App = new Application();
                App.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                Datos.Cargar();
                var ctrl = new Controlador();
                ctrl.Iniciar();
                App.Run();
            }
            return 0;
        }

        // Escribe en un archivo la grilla de varias semanas. Sirve para verificar el horario.
        static int Volcar(string ruta)
        {
            Datos.Cargar();
            var sb = new System.Text.StringBuilder();
            var lunes = Horario.LunesVisible(Ahora().Date);
            for (int s = 0; s < 8; s++)
            {
                sb.AppendLine("Semana " + lunes.AddDays(7 * s).ToString("yyyy-MM-dd"));
                for (int d = 0; d < 6; d++)
                {
                    var c = Datos.Horario.Celdas(lunes.AddDays(7 * s + d));
                    sb.AppendLine("  " + Horario.DIAS[d] + ": " + string.Join(" ", c.Select(a => a == null ? "--" : a.Id)));
                }
            }
            File.WriteAllText(ruta, sb.ToString());
            return 0;
        }

        public static string Recurso(string nombre)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(nombre))
            using (var r = new StreamReader(s, System.Text.Encoding.UTF8)) return r.ReadToEnd();
        }
    }

    static class Json
    {
        static JavaScriptSerializer Ser()
        {
            var s = new JavaScriptSerializer();
            s.MaxJsonLength = int.MaxValue;
            return s;
        }
        public static object Leer(string t) { return Ser().DeserializeObject(t); }
        public static string Escribir(object o) { return Ser().Serialize(o); }
    }

    class Asignatura
    {
        public string Id, Nombre, Sala, Color;
        public int Orden;
    }

    class Bloque
    {
        public string Asignatura;
        public HashSet<int> Bloques;
    }

    class Excepcion
    {
        public DateTime Desde, Hasta;
        public bool QuitarTodo;
        public List<Bloque> Quitar, Agregar;
    }

    /// <summary>Horario base por día de la semana más excepciones por fecha o rango.</summary>
    class Horario
    {
        public static readonly string[] DIAS = { "LUN", "MAR", "MIE", "JUE", "VIE", "SAB" };

        public string Titulo;
        public List<string> Franjas = new List<string>();
        public Dictionary<string, Asignatura> Asignaturas = new Dictionary<string, Asignatura>();
        DateTime? desde, hasta;
        Dictionary<string, List<Bloque>> semana = new Dictionary<string, List<Bloque>>();
        List<Excepcion> excepciones = new List<Excepcion>();

        static DateTime Fecha(object o)
        {
            return DateTime.ParseExact((string)o, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        }

        public Horario(string texto)
        {
            var j = (Dict)Json.Leer(texto);
            Titulo = j.ContainsKey("titulo") ? (string)j["titulo"] : "Horario";
            if (j.ContainsKey("vigencia"))
            {
                var v = (Dict)j["vigencia"];
                if (v.ContainsKey("desde")) desde = Fecha(v["desde"]);
                if (v.ContainsKey("hasta")) hasta = Fecha(v["hasta"]);
            }
            foreach (var f in (object[])j["franjas"]) Franjas.Add((string)f);

            int orden = 0;
            foreach (var kv in (Dict)j["asignaturas"])
            {
                var a = (Dict)kv.Value;
                Asignaturas[kv.Key] = new Asignatura
                {
                    Id = kv.Key,
                    Nombre = (string)a["nombre"],
                    Sala = a.ContainsKey("sala") ? (string)a["sala"] : "",
                    Color = a.ContainsKey("color") ? (string)a["color"] : "#DDDDDD",
                    Orden = orden++
                };
            }

            var sem = (Dict)j["semana"];
            foreach (var d in DIAS) semana[d] = sem.ContainsKey(d) ? Bloques(sem[d]) : new List<Bloque>();

            if (j.ContainsKey("excepciones"))
            {
                foreach (Dict e in (object[])j["excepciones"])
                {
                    var d = Fecha(e["desde"]);
                    excepciones.Add(new Excepcion
                    {
                        Desde = d,
                        Hasta = e.ContainsKey("hasta") ? Fecha(e["hasta"]) : d,
                        QuitarTodo = e.ContainsKey("quitarTodo") && (bool)e["quitarTodo"],
                        Quitar = e.ContainsKey("quitar") ? Bloques(e["quitar"]) : new List<Bloque>(),
                        Agregar = e.ContainsKey("agregar") ? Bloques(e["agregar"]) : new List<Bloque>()
                    });
                }
            }
        }

        static List<Bloque> Bloques(object o)
        {
            var r = new List<Bloque>();
            foreach (Dict b in (object[])o)
            {
                r.Add(new Bloque
                {
                    Asignatura = (string)b["asignatura"],
                    Bloques = b.ContainsKey("bloques") ? new HashSet<int>(((object[])b["bloques"]).Select(Convert.ToInt32)) : null
                });
            }
            return r;
        }

        /// <summary>El domingo ya no queda ningún día visible de esa semana, así que muestra la siguiente.</summary>
        public static DateTime LunesVisible(DateTime hoy)
        {
            if (hoy.DayOfWeek == DayOfWeek.Sunday) return hoy.AddDays(1).Date;
            return hoy.AddDays(-((int)hoy.DayOfWeek - 1)).Date;
        }

        void Poner(Asignatura[] salida, Bloque b)
        {
            Asignatura a;
            if (!Asignaturas.TryGetValue(b.Asignatura, out a)) return;
            for (int i = 0; i < salida.Length; i++)
                if (b.Bloques == null || b.Bloques.Contains(i + 1)) salida[i] = a;
        }

        /// <summary>Una posición por franja, null si ese bloque está libre en esa fecha.</summary>
        public Asignatura[] Celdas(DateTime fecha)
        {
            var o = new Asignatura[Franjas.Count];
            if (fecha.DayOfWeek == DayOfWeek.Sunday) return o;
            if ((desde.HasValue && fecha < desde.Value) || (hasta.HasValue && fecha > hasta.Value)) return o;

            foreach (var b in semana[DIAS[(int)fecha.DayOfWeek - 1]]) Poner(o, b);
            foreach (var e in excepciones)
            {
                if (fecha < e.Desde || fecha > e.Hasta) continue;
                if (e.QuitarTodo) Array.Clear(o, 0, o.Length);
                foreach (var q in e.Quitar)
                    for (int i = 0; i < o.Length; i++)
                        if (o[i] != null && o[i].Id == q.Asignatura && (q.Bloques == null || q.Bloques.Contains(i + 1))) o[i] = null;
                foreach (var b in e.Agregar) Poner(o, b);
            }
            return o;
        }
    }

    /// <summary>Tema actual, con las mismas claves que temas.json.</summary>
    class Tema
    {
        public Dict D;
        public Tema(Dict d) { D = d; }

        public string Texto(string k, string def = "") { return D.ContainsKey(k) && D[k] != null ? D[k].ToString() : def; }
        public int Num(string k, int def) { return D.ContainsKey(k) ? Convert.ToInt32(D[k]) : def; }
        public bool Bool(string k, bool def) { return D.ContainsKey(k) ? Convert.ToBoolean(D[k]) : def; }

        public static Color Col(string hex, byte alfa = 255)
        {
            Color c;
            try { c = (Color)ColorConverter.ConvertFromString(hex); }
            catch (Exception) { c = Colors.Gray; }
            c.A = alfa;
            return c;
        }

        public Color Color(string k, byte alfa = 255) { return Col(Texto(k, "#808080"), alfa); }
        public byte Alfa(string k) { return (byte)Math.Max(1, Math.Min(100, Num(k, 100)) * 255 / 100); }
        public byte AlfaDesdeCero(string k) { return (byte)(Math.Max(0, Math.Min(100, Num(k, 0))) * 255 / 100); }

        public string HexDe(Asignatura a)
        {
            if (D.ContainsKey("coloresAsignatura"))
            {
                var m = (Dict)D["coloresAsignatura"];
                if (m.ContainsKey(a.Id)) return (string)m[a.Id];
            }
            if (D.ContainsKey("colores"))
            {
                var p = (object[])Lista(D["colores"]);
                if (a.Orden < p.Length) return (string)p[a.Orden];
            }
            return a.Color;
        }

        static object[] Lista(object o)
        {
            var arr = o as object[];
            if (arr != null) return arr;
            return ((System.Collections.ArrayList)o).ToArray();
        }

        public void PonerColorAsignatura(string id, string hex)
        {
            if (!D.ContainsKey("coloresAsignatura")) D["coloresAsignatura"] = new Dict();
            ((Dict)D["coloresAsignatura"])[id] = hex;
        }
    }

    static class Datos
    {
        public static Horario Horario;
        public static Tema Tema;
        public static List<Dict> Presets = new List<Dict>();
        public static Dict Cfg;

        public static string RutaHorario { get { return Path.Combine(Program.DirDatos, "horario.json"); } }
        static string RutaCfg { get { return Path.Combine(Program.DirDatos, "config.json"); } }

        public static void Cargar()
        {
            foreach (Dict p in (object[])Json.Leer(Program.Recurso("temas.json"))) Presets.Add(p);
            Cfg = File.Exists(RutaCfg) ? LeerCfg() : new Dict();
            Tema = new Tema(Cfg.ContainsKey("tema") ? (Dict)Cfg["tema"] : Copia(Presets[0]));
            if (!File.Exists(RutaHorario)) RestaurarHorario();
            else
            {
                try { RecargarHorario(); }
                catch (Exception) { Horario = new Horario(Program.Recurso("horario.json")); }
            }
        }

        static Dict LeerCfg()
        {
            try { return (Dict)Json.Leer(File.ReadAllText(RutaCfg)); }
            catch (Exception) { return new Dict(); }
        }

        public static void RestaurarHorario()
        {
            File.WriteAllText(RutaHorario, Program.Recurso("horario.json"), new System.Text.UTF8Encoding(false));
            RecargarHorario();
        }

        public static void RecargarHorario() { Horario = new Horario(File.ReadAllText(RutaHorario)); }

        public static Dict Copia(Dict d) { return (Dict)Json.Leer(Json.Escribir(d)); }

        public static void AplicarPreset(Dict preset)
        {
            var n = Copia(preset);
            foreach (var k in new[] { "mostrarSala", "resaltarHoy", "imagen", "negrita", "opacidadHoras", "escalaHoras" })
                if (Tema.D.ContainsKey(k)) n[k] = Tema.D[k];
            Tema = new Tema(n);
        }

        public static void Guardar()
        {
            Cfg["tema"] = Tema.D;
            File.WriteAllText(RutaCfg, Json.Escribir(Cfg), new System.Text.UTF8Encoding(false));
        }

        public static double Num(string k, double def) { return Cfg.ContainsKey(k) ? Convert.ToDouble(Cfg[k]) : def; }
        public static bool Bool(string k, bool def) { return Cfg.ContainsKey(k) ? Convert.ToBoolean(Cfg[k]) : def; }
    }

    static class Nativo
    {
        public const int GWL_EXSTYLE = -20, GWLP_HWNDPARENT = -8;
        public const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        public const int WM_WINDOWPOSCHANGING = 0x46, WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;
        public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10;
        public static readonly IntPtr HWND_BOTTOM = new IntPtr(1);

        [StructLayout(LayoutKind.Sequential)]
        public struct WINDOWPOS
        {
            public IntPtr hwnd, hwndInsertAfter;
            public int x, y, cx, cy;
            public uint flags;
        }

        [DllImport("user32.dll")] public static extern IntPtr GetShellWindow();
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    }

    class WidgetWindow : Window
    {
        const double ALTO_CABECERA = 48, ALTO_DIAS = 38;
        static readonly string[] NOMBRES = { "LUN", "MAR", "MIÉ", "JUE", "VIE", "SÁB" };

        public Action<Point> PedirMenu;
        Grid raiz;
        IntPtr hwnd;
        int desplazamiento;
        DateTime ultimoDia;
        bool permitirZ;
        readonly DispatcherTimer reloj;

        public bool ModoEscritorio { get { return !Datos.Cfg.ContainsKey("modo") || (string)Datos.Cfg["modo"] == "escritorio"; } }
        public bool Bloqueado { get { return Datos.Bool("bloqueado", false); } }

        public WidgetWindow()
        {
            Title = "Horario";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            FontFamily = new FontFamily("Segoe UI");

            var area = SystemParameters.WorkArea;
            Width = Datos.Num("ancho", 640);
            Height = Datos.Num("alto", 430);
            Left = Datos.Num("x", area.Right - Width - 24);
            Top = Datos.Num("y", area.Top + 24);
            if (Left > SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 80 || Left + Width < SystemParameters.VirtualScreenLeft + 80 ||
                Top > SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 40 || Top < SystemParameters.VirtualScreenTop)
            {
                Left = area.Right - Width - 24;
                Top = area.Top + 24;
            }

            raiz = new Grid();
            Content = raiz;
            SourceInitialized += delegate
            {
                hwnd = new WindowInteropHelper(this).Handle;
                HwndSource.FromHwnd(hwnd).AddHook(Gancho);
                AplicarModo();
            };
            SizeChanged += delegate { Pintar(); };
            MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                if (PedirMenu != null) PedirMenu(new Point());
            };

            ultimoDia = Program.Ahora().Date;
            reloj = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
            reloj.Tick += delegate { RevisarFecha(); };
            reloj.Start();
            SystemEvents.TimeChanged += AlCambiarHora;
            SystemEvents.PowerModeChanged += AlCambiarEnergia;
            Closed += delegate
            {
                reloj.Stop();
                SystemEvents.TimeChanged -= AlCambiarHora;
                SystemEvents.PowerModeChanged -= AlCambiarEnergia;
            };
            Pintar();
        }

        void AlCambiarHora(object s, EventArgs e) { Dispatcher.BeginInvoke(new Action(RevisarFecha)); }
        void AlCambiarEnergia(object s, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume) Dispatcher.BeginInvoke(new Action(RevisarFecha));
        }

        void RevisarFecha()
        {
            var hoy = Program.Ahora().Date;
            if (hoy == ultimoDia) return;
            if (Horario.LunesVisible(hoy) != Horario.LunesVisible(ultimoDia)) desplazamiento = 0;
            ultimoDia = hoy;
            Pintar();
        }

        IntPtr Gancho(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool manejado)
        {
            if (!ModoEscritorio) return IntPtr.Zero;
            if (msg == Nativo.WM_MOUSEACTIVATE)
            {
                manejado = true;
                return new IntPtr(Nativo.MA_NOACTIVATE);
            }
            if (msg == Nativo.WM_WINDOWPOSCHANGING && !permitirZ)
            {
                var p = (Nativo.WINDOWPOS)Marshal.PtrToStructure(l, typeof(Nativo.WINDOWPOS));
                p.flags |= Nativo.SWP_NOZORDER;
                Marshal.StructureToPtr(p, l, false);
            }
            return IntPtr.Zero;
        }

        /// <summary>
        /// En modo escritorio la ventana queda como propiedad del escritorio: se mantiene debajo
        /// de las demás aplicaciones y no desaparece con "Mostrar escritorio".
        /// </summary>
        public void AplicarModo()
        {
            if (hwnd == IntPtr.Zero) return;
            long ex = Nativo.GetWindowLongPtr(hwnd, Nativo.GWL_EXSTYLE).ToInt64() | Nativo.WS_EX_TOOLWINDOW;
            if (ModoEscritorio)
            {
                Topmost = false;
                Nativo.SetWindowLongPtr(hwnd, Nativo.GWL_EXSTYLE, new IntPtr(ex | Nativo.WS_EX_NOACTIVATE));
                Nativo.SetWindowLongPtr(hwnd, Nativo.GWLP_HWNDPARENT, Nativo.GetShellWindow());
                permitirZ = true;
                Nativo.SetWindowPos(hwnd, Nativo.HWND_BOTTOM, 0, 0, 0, 0, Nativo.SWP_NOMOVE | Nativo.SWP_NOSIZE | Nativo.SWP_NOACTIVATE);
                permitirZ = false;
            }
            else
            {
                Nativo.SetWindowLongPtr(hwnd, Nativo.GWLP_HWNDPARENT, IntPtr.Zero);
                Nativo.SetWindowLongPtr(hwnd, Nativo.GWL_EXSTYLE, new IntPtr(ex & ~(long)Nativo.WS_EX_NOACTIVATE));
                Topmost = true;
            }
        }

        public void IrAHoy() { desplazamiento = 0; Pintar(); }

        void GuardarGeometria()
        {
            Datos.Cfg["x"] = Left;
            Datos.Cfg["y"] = Top;
            Datos.Cfg["ancho"] = Width;
            Datos.Cfg["alto"] = Height;
            Datos.Guardar();
        }

        public void Pintar()
        {
            var t = Datos.Tema;
            var h = Datos.Horario;
            double ancho = ActualWidth > 0 ? ActualWidth : Width;
            double alto = ActualHeight > 0 ? ActualHeight : Height;
            double r = Math.Min(t.Num("radio", 24), Math.Min(ancho, alto) / 2);

            raiz.Children.Clear();
            raiz.RowDefinitions.Clear();
            raiz.ColumnDefinitions.Clear();
            raiz.Clip = new RectangleGeometry(new Rect(0, 0, ancho, alto), r, r);
            raiz.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ALTO_CABECERA) });
            raiz.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var fondo = new Border { Background = PincelFondo(t) };
            Grid.SetRow(fondo, 1);
            raiz.Children.Add(fondo);

            var hoy = Program.Ahora().Date;
            var lunes = Horario.LunesVisible(hoy).AddDays(7 * desplazamiento);
            raiz.Children.Add(Cabecera(t, h, lunes));

            var grilla = Grilla(t, h, lunes, hoy, ancho, alto, r);
            Grid.SetRow(grilla, 1);
            raiz.Children.Add(grilla);

            if (!Bloqueado)
            {
                var asa = Asa(t);
                Grid.SetRow(asa, 1);
                raiz.Children.Add(asa);
            }
        }

        Brush PincelFondo(Tema t)
        {
            byte a = t.Alfa("opacidadFondo");
            string tipo = t.Texto("tipoFondo", "solido");
            string ruta = t.Texto("imagen");
            if (tipo == "imagen" && File.Exists(ruta))
            {
                try
                {
                    var img = new BitmapImage();
                    img.BeginInit();
                    img.UriSource = new Uri(ruta);
                    img.CacheOption = BitmapCacheOption.OnLoad;
                    img.DecodePixelWidth = 1600;
                    img.EndInit();
                    return new ImageBrush(img) { Stretch = Stretch.UniformToFill, Opacity = a / 255.0 };
                }
                catch (Exception) { }
            }
            if (tipo == "degradado")
                return new LinearGradientBrush(t.Color("fondo", a), t.Color("fondo2", a), new Point(0, 0), new Point(1, 1));
            return new SolidColorBrush(t.Color("fondo", a));
        }

        static string Corta(DateTime f) { return f.ToString("dd/MM/yy", System.Globalization.CultureInfo.InvariantCulture); }

        static string EtiquetaSemana(int d)
        {
            if (d == 0) return "Esta semana";
            if (d == 1) return "Próxima semana";
            if (d == -1) return "Semana pasada";
            return d > 1 ? "En " + d + " semanas" : "Hace " + (-d) + " semanas";
        }

        UIElement Cabecera(Tema t, Horario h, DateTime lunes)
        {
            var color = new SolidColorBrush(t.Color("cabeceraTexto"));
            var borde = new Border { Background = new SolidColorBrush(t.Color("cabecera", t.Alfa("opacidadCabecera"))) };
            var dock = new DockPanel { Margin = new Thickness(16, 0, 8, 0) };
            borde.Child = dock;
            borde.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (Bloqueado) return;
                try { DragMove(); GuardarGeometria(); }
                catch (InvalidOperationException) { }
            };

            var nav = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(nav, Dock.Right);
            nav.Children.Add(Boton("<", color, 20, true, delegate { desplazamiento--; Pintar(); }));
            nav.Children.Add(Boton("Hoy", color, 14, false, IrAHoy));
            nav.Children.Add(Boton(">", color, 20, true, delegate { desplazamiento++; Pintar(); }));
            dock.Children.Add(nav);

            var textos = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            textos.Children.Add(new TextBlock
            {
                Text = h.Titulo + " | " + EtiquetaSemana(desplazamiento),
                Foreground = color,
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            textos.Children.Add(new TextBlock
            {
                Text = Corta(lunes) + " - " + Corta(lunes.AddDays(5)),
                Foreground = color,
                FontSize = 12,
                Opacity = 0.8
            });
            dock.Children.Add(textos);
            return borde;
        }

        UIElement Boton(string texto, Brush color, double tamano, bool negrita, Action accion)
        {
            var b = new Border
            {
                Width = texto.Length > 1 ? 46 : 36,
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(0, 6, 0, 6)
            };
            b.Child = new TextBlock
            {
                Text = texto,
                Foreground = color,
                FontSize = tamano,
                FontWeight = negrita ? FontWeights.Bold : FontWeights.Normal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            b.MouseEnter += delegate { b.Background = new SolidColorBrush(Color.FromArgb(48, 128, 128, 128)); };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; accion(); };
            return b;
        }

        UIElement Grilla(Tema t, Horario h, DateTime lunes, DateTime hoy, double ancho, double alto, double r)
        {
            var g = new Grid();
            for (int c = 0; c < 7; c++) g.ColumnDefinitions.Add(new ColumnDefinition());
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ALTO_DIAS) });
            foreach (var f in h.Franjas) g.RowDefinitions.Add(new RowDefinition());
            double pie = r * 0.4;
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(pie) });

            double altoFila = Math.Max(alto - ALTO_CABECERA - ALTO_DIAS - pie, 60) / Math.Max(h.Franjas.Count, 1);
            double tamBase = Math.Max(8, Math.Min(15, altoFila * 0.215));
            double tam = tamBase * t.Num("escalaTexto", 100) / 100.0;
            // Tope para que la hora siempre quepa en dos líneas dentro de su fila.
            double tamHoras = Math.Min(tamBase * t.Num("escalaHoras", 100) / 100.0, altoFila / 2.75);
            tam = AjustarAPalabraMasLarga(h, tam, ancho / 7);

            var banda = new Border { Background = new SolidColorBrush(t.Color("filaDias", t.Alfa("opacidadCabecera"))) };
            Grid.SetColumnSpan(banda, 7);
            g.Children.Add(banda);

            var colorDias = new SolidColorBrush(t.Color("filaDiasTexto"));
            Poner(g, 0, 0, null, TextoSimple("HORA", colorDias, tam, true));
            for (int d = 0; d < 6; d++)
            {
                var fecha = lunes.AddDays(d);
                bool esHoy = fecha == hoy && t.Bool("resaltarHoy", true);
                var tb = TextoSimple(NOMBRES[d], esHoy ? new SolidColorBrush(t.Color("hoyTexto")) : colorDias, tam, true);
                tb.Inlines.Add(new LineBreak());
                tb.Inlines.Add(new Run(fecha.Day.ToString()) { FontWeight = FontWeights.Normal });
                Poner(g, 0, d + 1, esHoy ? new SolidColorBrush(t.Color("hoy")) : null, tb);
            }

            var franjaHoras = new Border { Background = new SolidColorBrush(t.Color("filaDias", t.AlfaDesdeCero("opacidadHoras"))) };
            Grid.SetRow(franjaHoras, 1);
            Grid.SetRowSpan(franjaHoras, h.Franjas.Count + 1);
            g.Children.Add(franjaHoras);

            var colorHora = new SolidColorBrush(t.Color("horaTexto"));
            var colorCelda = new SolidColorBrush(t.Color("celdaTexto"));
            byte alfaCelda = t.Alfa("opacidadCeldas");
            bool sala = t.Bool("mostrarSala", true);
            for (int f = 0; f < h.Franjas.Count; f++)
            {
                // El espacio de ancho cero deja que la hora pase a dos líneas si no cabe en la columna.
                var hora = TextoSimple(h.Franjas[f].Replace("-", "-\u200B"), colorHora, tamHoras, false);
                if (t.Bool("negrita", false)) hora.Inlines.FirstInline.FontWeight = FontWeights.Bold;
                Poner(g, f + 1, 0, null, hora);
            }
            for (int d = 0; d < 6; d++)
            {
                var celdas = h.Celdas(lunes.AddDays(d));
                for (int f = 0; f < celdas.Length; f++)
                {
                    var a = celdas[f];
                    if (a == null) continue;
                    var tb = TextoSimple(a.Nombre, colorCelda, tam, true);
                    if (sala && a.Sala.Length > 0)
                    {
                        tb.Inlines.Add(new LineBreak());
                        tb.Inlines.Add(new Run(a.Sala) { FontWeight = FontWeights.Normal, FontSize = tam * 0.85 });
                    }
                    Poner(g, f + 1, d + 1, new SolidColorBrush(Tema.Col(t.HexDe(a), alfaCelda)), tb);
                }
            }
            return g;
        }

        // Evita que una palabra larga se corte a la mitad dentro de la columna.
        double AjustarAPalabraMasLarga(Horario h, double tam, double anchoColumna)
        {
            var letra = new Typeface(FontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
            double mayor = 0;
            foreach (var a in h.Asignaturas.Values)
                foreach (var palabra in a.Nombre.Split(' '))
                    mayor = Math.Max(mayor, new FormattedText(palabra, System.Globalization.CultureInfo.InvariantCulture,
                        FlowDirection.LeftToRight, letra, tam, Brushes.Black, 1.0).WidthIncludingTrailingWhitespace);
            double disponible = anchoColumna - 8;
            return mayor > disponible ? Math.Max(7, tam * disponible / mayor) : tam;
        }

        static TextBlock TextoSimple(string texto, Brush color, double tam, bool negrita)
        {
            var tb = new TextBlock
            {
                Foreground = color,
                FontSize = tam,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 2, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            tb.Inlines.Add(new Run(texto) { FontWeight = negrita ? FontWeights.SemiBold : FontWeights.Normal });
            return tb;
        }

        static void Poner(Grid g, int fila, int col, Brush fondo, UIElement hijo)
        {
            var b = new Border { Background = fondo, Child = hijo, ClipToBounds = true };
            Grid.SetRow(b, fila);
            Grid.SetColumn(b, col);
            g.Children.Add(b);
        }

        UIElement Asa(Tema t)
        {
            var fabrica = new FrameworkElementFactory(typeof(TextBlock));
            fabrica.SetValue(TextBlock.TextProperty, "◢");
            fabrica.SetValue(TextBlock.FontSizeProperty, 11.0);
            fabrica.SetValue(TextBlock.ForegroundProperty, new SolidColorBrush(t.Color("horaTexto", 140)));
            fabrica.SetValue(TextBlock.BackgroundProperty, new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)));
            var asa = new Thumb
            {
                Width = 18,
                Height = 18,
                Cursor = Cursors.SizeNWSE,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 4, 4),
                Template = new ControlTemplate(typeof(Thumb)) { VisualTree = fabrica }
            };
            asa.DragDelta += delegate(object s, DragDeltaEventArgs e)
            {
                Width = Math.Max(380, Width + e.HorizontalChange);
                Height = Math.Max(260, Height + e.VerticalChange);
            };
            asa.DragCompleted += delegate { GuardarGeometria(); };
            return asa;
        }
    }

    class VentanaTema : Window
    {
        readonly StackPanel panel = new StackPanel { Margin = new Thickness(18) };
        readonly Action alCambiar;

        public VentanaTema(Action alCambiar)
        {
            this.alCambiar = alCambiar;
            Title = "Personalizar widget";
            Width = 440;
            Height = 680;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI");
            Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Construir();
        }

        void Construir()
        {
            panel.Children.Clear();
            var t = Datos.Tema;

            Seccion("Temas");
            var temas = new WrapPanel();
            foreach (var p in Datos.Presets)
            {
                var preset = p;
                var b = new Button
                {
                    Content = (string)p["nombre"],
                    Padding = new Thickness(12, 5, 12, 5),
                    Margin = new Thickness(0, 0, 6, 6),
                    Background = new SolidColorBrush(Tema.Col((string)p["cabecera"])),
                    Foreground = new SolidColorBrush(Tema.Col((string)p["cabeceraTexto"]))
                };
                b.Click += delegate
                {
                    Datos.AplicarPreset(preset);
                    Aplicar();
                    Construir();
                };
                temas.Children.Add(b);
            }
            panel.Children.Add(temas);

            Seccion("Colores");
            FilaColor("Cabecera", "cabecera");
            FilaColor("Texto de cabecera", "cabeceraTexto");
            FilaColor("Fila de días", "filaDias");
            FilaColor("Texto de días", "filaDiasTexto");
            FilaColor("Día de hoy", "hoy");
            FilaColor("Texto del día de hoy", "hoyTexto");
            FilaColor("Texto de horas", "horaTexto");
            FilaColor("Texto de bloques", "celdaTexto");

            Seccion("Colores por asignatura");
            foreach (var a in Datos.Horario.Asignaturas.Values.OrderBy(x => x.Orden))
            {
                var asig = a;
                FilaMuestra(a.Nombre, t.HexDe(a), delegate(string hex) { Datos.Tema.PonerColorAsignatura(asig.Id, hex); Aplicar(); });
            }

            Seccion("Fondo");
            var tipos = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            foreach (var par in new[] { new[] { "solido", "Sólido" }, new[] { "degradado", "Degradado" }, new[] { "imagen", "Imagen" } })
            {
                var clave = par[0];
                var r = new RadioButton { Content = par[1], GroupName = "fondo", Margin = new Thickness(0, 0, 14, 0), IsChecked = t.Texto("tipoFondo") == clave };
                r.Checked += delegate
                {
                    Datos.Tema.D["tipoFondo"] = clave;
                    Aplicar();
                    if (clave == "imagen" && !File.Exists(Datos.Tema.Texto("imagen"))) ElegirImagen();
                };
                tipos.Children.Add(r);
            }
            panel.Children.Add(tipos);
            FilaColor("Color de fondo", "fondo");
            FilaColor("Segundo color (degradado)", "fondo2");
            var img = new Button { Content = "Elegir imagen de fondo…", Padding = new Thickness(10, 4, 10, 4), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) };
            img.Click += delegate { ElegirImagen(); };
            panel.Children.Add(img);

            Seccion("Transparencia y forma");
            Deslizador("Opacidad del fondo", "opacidadFondo", 0, 100, "%");
            Deslizador("Opacidad de cabecera", "opacidadCabecera", 0, 100, "%");
            Deslizador("Opacidad de bloques de clases", "opacidadCeldas", 0, 100, "%");
            Deslizador("Opacidad de la franja de horas", "opacidadHoras", 0, 100, "%", 0);
            Deslizador("Esquinas redondeadas", "radio", 0, 40, " px");
            Deslizador("Tamaño del texto (clases y días)", "escalaTexto", 70, 150, "%");
            Deslizador("Tamaño de las horas", "escalaHoras", 70, 200, "%", 100);

            Seccion("Mostrar");
            Casilla("Horas en negrita", "negrita", false);
            Casilla("Sala de cada bloque", "mostrarSala");
            Casilla("Resaltar el día de hoy", "resaltarHoy");
        }

        void Aplicar()
        {
            Datos.Guardar();
            alCambiar();
        }

        void Seccion(string texto)
        {
            panel.Children.Add(new TextBlock
            {
                Text = texto,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Tema.Col("#1A3E7A")),
                Margin = new Thickness(0, 14, 0, 6)
            });
        }

        void FilaColor(string nombre, string clave)
        {
            FilaMuestra(nombre, Datos.Tema.Texto(clave, "#808080"), delegate(string hex) { Datos.Tema.D[clave] = hex; Aplicar(); });
        }

        void FilaMuestra(string nombre, string hex, Action<string> alElegir)
        {
            var fila = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var muestra = new Button { Width = 56, Height = 24, Background = new SolidColorBrush(Tema.Col(hex)) };
            string actual = hex;
            muestra.Click += delegate
            {
                var dlg = new SelectorColor(actual, nombre) { Owner = this };
                if (dlg.ShowDialog() != true) return;
                actual = dlg.Hex;
                muestra.Background = new SolidColorBrush(Tema.Col(actual));
                alElegir(actual);
            };
            DockPanel.SetDock(muestra, Dock.Right);
            fila.Children.Add(muestra);
            fila.Children.Add(new TextBlock { Text = nombre, VerticalAlignment = VerticalAlignment.Center });
            panel.Children.Add(fila);
        }

        void Deslizador(string nombre, string clave, int min, int max, string unidad, int? defecto = null)
        {
            int ini = Math.Max(min, Math.Min(max, Datos.Tema.Num(clave, defecto ?? max)));
            var etiqueta = new TextBlock { Text = nombre + ": " + ini + unidad, Margin = new Thickness(0, 4, 0, 0) };
            var s = new Slider { Minimum = min, Maximum = max, Value = ini, IsSnapToTickEnabled = true, TickFrequency = 1 };
            s.ValueChanged += delegate
            {
                etiqueta.Text = nombre + ": " + (int)s.Value + unidad;
                Datos.Tema.D[clave] = (int)s.Value;
                Aplicar();
            };
            panel.Children.Add(etiqueta);
            panel.Children.Add(s);
        }

        void Casilla(string nombre, string clave, bool defecto = true)
        {
            var c = new CheckBox { Content = nombre, IsChecked = Datos.Tema.Bool(clave, defecto), Margin = new Thickness(0, 2, 0, 2) };
            RoutedEventHandler h = delegate { Datos.Tema.D[clave] = c.IsChecked == true; Aplicar(); };
            c.Checked += h;
            c.Unchecked += h;
            panel.Children.Add(c);
        }

        void ElegirImagen()
        {
            var d = new OpenFileDialog { Filter = "Imágenes|*.jpg;*.jpeg;*.png;*.bmp" };
            if (d.ShowDialog(this) != true) return;
            string destino = Path.Combine(Program.DirDatos, "fondo" + Path.GetExtension(d.FileName));
            File.Copy(d.FileName, destino, true);
            Datos.Tema.D["imagen"] = destino;
            Datos.Tema.D["tipoFondo"] = "imagen";
            Aplicar();
            Construir();
        }
    }

    /// <summary>Selector de color: barra vertical de tono y cuadro de saturación y brillo.</summary>
    class SelectorColor : Window
    {
        const double ANCHO_CUADRO = 260, ALTO = 240, RADIO_MARCA = 9;

        double h, s, v;
        readonly Rectangle baseTono = new Rectangle { Width = ANCHO_CUADRO, Height = ALTO };
        readonly Ellipse marcaTono = new Ellipse { Width = RADIO_MARCA * 2, Height = RADIO_MARCA * 2, Stroke = new SolidColorBrush(Tema.Col("#333333")), StrokeThickness = 2, IsHitTestVisible = false };
        readonly Ellipse marcaCuadro = new Ellipse { Width = RADIO_MARCA * 2, Height = RADIO_MARCA * 2, Stroke = new SolidColorBrush(Tema.Col("#999999")), StrokeThickness = 3, IsHitTestVisible = false };
        readonly Border muestra = new Border { Width = 56, Height = 28, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Tema.Col("#999999")) };
        readonly TextBox hex = new TextBox { Width = 90, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        bool interno;

        public string Hex { get; private set; }

        public SelectorColor(string inicial, string titulo)
        {
            Title = "Elegir color: " + titulo;
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FontFamily = new FontFamily("Segoe UI");

            var barra = new Canvas { Width = RADIO_MARCA * 2, Height = ALTO, Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 16, 0) };
            var degradado = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            var tonos = new[] { Colors.Red, Colors.Magenta, Colors.Blue, Colors.Cyan, Colors.Lime, Colors.Yellow, Colors.Red };
            for (int i = 0; i < tonos.Length; i++) degradado.GradientStops.Add(new GradientStop(tonos[i], i / 6.0));
            var linea = new Rectangle { Width = 10, Height = ALTO, RadiusX = 5, RadiusY = 5, Fill = degradado, IsHitTestVisible = false };
            Canvas.SetLeft(linea, RADIO_MARCA - 5);
            barra.Children.Add(linea);
            barra.Children.Add(marcaTono);
            Arrastrar(barra, delegate(Point p)
            {
                h = (1 - Limitar(p.Y / ALTO)) * 359.9;
                Actualizar(true);
            });

            var cuadro = new Canvas { Width = ANCHO_CUADRO, Height = ALTO, Background = Brushes.Transparent, Cursor = Cursors.Cross };
            cuadro.Children.Add(baseTono);
            cuadro.Children.Add(new Rectangle
            {
                Width = ANCHO_CUADRO, Height = ALTO, IsHitTestVisible = false,
                Fill = new LinearGradientBrush(Color.FromArgb(0, 255, 255, 255), Colors.White, new Point(0, 0), new Point(1, 0))
            });
            cuadro.Children.Add(new Rectangle
            {
                Width = ANCHO_CUADRO, Height = ALTO, IsHitTestVisible = false,
                Fill = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, new Point(0, 0), new Point(0, 1))
            });
            cuadro.Children.Add(marcaCuadro);
            Arrastrar(cuadro, delegate(Point p)
            {
                s = 1 - Limitar(p.X / ANCHO_CUADRO);
                v = 1 - Limitar(p.Y / ALTO);
                Actualizar(true);
            });

            var zona = new StackPanel { Orientation = Orientation.Horizontal };
            zona.Children.Add(barra);
            zona.Children.Add(cuadro);

            var ok = new Button { Content = "Aceptar", MinWidth = 76, IsDefault = true };
            ok.Click += delegate { DialogResult = true; };
            var cancelar = new Button { Content = "Cancelar", MinWidth = 76, IsCancel = true, Margin = new Thickness(8, 0, 0, 0) };
            var botones = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            botones.Children.Add(ok);
            botones.Children.Add(cancelar);

            var abajo = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
            DockPanel.SetDock(botones, Dock.Right);
            abajo.Children.Add(botones);
            abajo.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { muestra, hex } });

            var todo = new StackPanel { Margin = new Thickness(16) };
            todo.Children.Add(zona);
            todo.Children.Add(abajo);
            Content = todo;

            hex.TextChanged += delegate
            {
                if (interno || hex.Text.Length != 7 || hex.Text[0] != '#') return;
                try { ColorConverter.ConvertFromString(hex.Text); }
                catch (FormatException) { return; }
                PonerDesdeHex(hex.Text);
                Actualizar(false);
            };

            PonerDesdeHex(inicial);
            Actualizar(true);
        }

        static double Limitar(double x) { return Math.Max(0, Math.Min(1, x)); }

        static void Arrastrar(Canvas zona, Action<Point> alMover)
        {
            zona.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e)
            {
                zona.CaptureMouse();
                alMover(e.GetPosition(zona));
            };
            zona.MouseMove += delegate(object o, MouseEventArgs e)
            {
                if (zona.IsMouseCaptured) alMover(e.GetPosition(zona));
            };
            zona.MouseLeftButtonUp += delegate { zona.ReleaseMouseCapture(); };
        }

        void PonerDesdeHex(string texto)
        {
            var c = Tema.Col(texto);
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
            v = max;
            s = max == 0 ? 0 : d / max;
            if (d == 0) return; // en los grises se mantiene el tono que había
            double t;
            if (max == r) t = (g - b) / d + (g < b ? 6 : 0);
            else if (max == g) t = (b - r) / d + 2;
            else t = (r - g) / d + 4;
            h = t * 60;
        }

        static Color DesdeHsv(double h, double s, double v)
        {
            double c = v * s, x = c * (1 - Math.Abs((h / 60) % 2 - 1)), m = v - c, r, g, b;
            if (h < 60) { r = c; g = x; b = 0; }
            else if (h < 120) { r = x; g = c; b = 0; }
            else if (h < 180) { r = 0; g = c; b = x; }
            else if (h < 240) { r = 0; g = x; b = c; }
            else if (h < 300) { r = x; g = 0; b = c; }
            else { r = c; g = 0; b = x; }
            return Color.FromRgb((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
        }

        void Actualizar(bool escribirHex)
        {
            var puro = new SolidColorBrush(DesdeHsv(h, 1, 1));
            baseTono.Fill = puro;
            marcaTono.Fill = puro;
            Canvas.SetLeft(marcaTono, 0);
            Canvas.SetTop(marcaTono, (1 - h / 360) * ALTO - RADIO_MARCA);
            Canvas.SetLeft(marcaCuadro, (1 - s) * ANCHO_CUADRO - RADIO_MARCA);
            Canvas.SetTop(marcaCuadro, (1 - v) * ALTO - RADIO_MARCA);

            var c = DesdeHsv(h, s, v);
            muestra.Background = new SolidColorBrush(c);
            Hex = string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
            if (escribirHex)
            {
                interno = true;
                hex.Text = Hex;
                interno = false;
            }
        }
    }

    /// <summary>Icono de bandeja, menú y vida de la ventana del widget.</summary>
    class Controlador
    {
        const string CLAVE_RUN = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string NOMBRE_RUN = "HorarioWidget";

        WidgetWindow widget;
        VentanaTema ventanaTema;
        WF.NotifyIcon bandeja;
        WF.ContextMenuStrip menu;
        WF.ToolStripMenuItem itemEscritorio, itemEncima, itemBloquear, itemInicio, itemVisible;
        FileSystemWatcher vigia;
        DispatcherTimer recarga;
        bool saliendo;

        public void Iniciar()
        {
            if (!Program.ModoPrueba && !Datos.Cfg.ContainsKey("autoinicio"))
            {
                Datos.Cfg["autoinicio"] = true;
                Datos.Guardar();
            }
            if (!Program.ModoPrueba) SincronizarAutoinicio();

            CrearMenu();
            string exe = Assembly.GetExecutingAssembly().Location;
            bandeja = new WF.NotifyIcon
            {
                Icon = SD.Icon.ExtractAssociatedIcon(exe),
                Text = "Horario Widget",
                Visible = true,
                ContextMenuStrip = menu
            };
            bandeja.DoubleClick += delegate { Alternar(); };
            Program.App.Exit += delegate { bandeja.Visible = false; bandeja.Dispose(); };

            CrearWidget();
            VigilarHorario();
        }

        void CrearWidget()
        {
            widget = new WidgetWindow();
            widget.PedirMenu = delegate
            {
                menu.Show(WF.Cursor.Position);
                Nativo.SetForegroundWindow(menu.Handle);
            };
            widget.Closed += delegate
            {
                if (!saliendo) EsperarEscritorioYRecrear();
            };
            if (Datos.Bool("visible", true)) widget.Show();
        }

        // Si Explorer se reinicia, Windows cierra la ventana junto con el escritorio.
        void EsperarEscritorioYRecrear()
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            t.Tick += delegate
            {
                if (Nativo.GetShellWindow() == IntPtr.Zero) return;
                t.Stop();
                CrearWidget();
            };
            t.Start();
        }

        void CrearMenu()
        {
            menu = new WF.ContextMenuStrip();
            menu.Items.Add("Personalizar tema…", null, delegate { AbrirTema(); });
            menu.Items.Add("Volver a esta semana", null, delegate { widget.IrAHoy(); });
            menu.Items.Add("Editar horario (JSON)", null, delegate { Process.Start("notepad.exe", "\"" + Datos.RutaHorario + "\""); });
            menu.Items.Add("Restaurar horario original", null, delegate { Datos.RestaurarHorario(); widget.Pintar(); });
            menu.Items.Add(new WF.ToolStripSeparator());
            itemEscritorio = new WF.ToolStripMenuItem("Fijo en el escritorio", null, delegate { CambiarModo("escritorio"); });
            itemEncima = new WF.ToolStripMenuItem("Siempre encima", null, delegate { CambiarModo("encima"); });
            itemBloquear = new WF.ToolStripMenuItem("Bloquear posición y tamaño", null, delegate
            {
                Datos.Cfg["bloqueado"] = !Datos.Bool("bloqueado", false);
                Datos.Guardar();
                widget.Pintar();
            });
            itemInicio = new WF.ToolStripMenuItem("Iniciar con Windows", null, delegate
            {
                Datos.Cfg["autoinicio"] = !Datos.Bool("autoinicio", true);
                Datos.Guardar();
                SincronizarAutoinicio();
            });
            itemVisible = new WF.ToolStripMenuItem("Mostrar widget", null, delegate { Alternar(); });
            menu.Items.Add(itemEscritorio);
            menu.Items.Add(itemEncima);
            menu.Items.Add(itemBloquear);
            menu.Items.Add(itemInicio);
            menu.Items.Add(itemVisible);
            menu.Items.Add(new WF.ToolStripSeparator());
            menu.Items.Add("Salir", null, delegate { Salir(); });
            menu.Opening += delegate
            {
                itemEscritorio.Checked = widget.ModoEscritorio;
                itemEncima.Checked = !widget.ModoEscritorio;
                itemBloquear.Checked = Datos.Bool("bloqueado", false);
                itemInicio.Checked = Datos.Bool("autoinicio", true);
                itemVisible.Checked = widget.IsVisible;
            };
        }

        void CambiarModo(string modo)
        {
            Datos.Cfg["modo"] = modo;
            Datos.Guardar();
            widget.AplicarModo();
        }

        void Alternar()
        {
            if (widget.IsVisible) widget.Hide();
            else
            {
                widget.Show();
                widget.AplicarModo();
            }
            Datos.Cfg["visible"] = widget.IsVisible;
            Datos.Guardar();
        }

        void AbrirTema()
        {
            if (ventanaTema != null) { ventanaTema.Activate(); return; }
            ventanaTema = new VentanaTema(delegate { widget.Pintar(); });
            ventanaTema.Closed += delegate { ventanaTema = null; };
            ventanaTema.Show();
            ventanaTema.Activate();
        }

        void SincronizarAutoinicio()
        {
            if (Program.ModoPrueba) return;
            using (var k = Registry.CurrentUser.CreateSubKey(CLAVE_RUN))
            {
                if (Datos.Bool("autoinicio", true)) k.SetValue(NOMBRE_RUN, "\"" + Assembly.GetExecutingAssembly().Location + "\"");
                else k.DeleteValue(NOMBRE_RUN, false);
            }
        }

        void VigilarHorario()
        {
            recarga = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
            recarga.Tick += delegate
            {
                recarga.Stop();
                try
                {
                    Datos.RecargarHorario();
                    widget.Pintar();
                }
                catch (Exception e)
                {
                    bandeja.ShowBalloonTip(6000, "El horario tiene un error", e.Message, WF.ToolTipIcon.Warning);
                }
            };
            vigia = new FileSystemWatcher(Program.DirDatos, "horario.json") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size };
            vigia.Changed += delegate { widget.Dispatcher.BeginInvoke(new Action(delegate { recarga.Stop(); recarga.Start(); })); };
            vigia.EnableRaisingEvents = true;
        }

        void Salir()
        {
            saliendo = true;
            Program.App.Shutdown();
        }
    }
}
