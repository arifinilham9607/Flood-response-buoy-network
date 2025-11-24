using MathNet.Numerics.IntegralTransforms;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
// STRICT NAMESPACE: NO OTHER USINGS

namespace FloodSimFinal
{
    // --- 1. STRUKTUR DATA (9 PARAMETER) ---
    public class CompData
    {
        public string Name { get; set; }
        public string Type { get; set; }
        public string Unit { get; set; }

        public double DefNoise { get; set; }
        public double DefBase { get; set; }
        public double DefAmp { get; set; }
        public double DefFreq { get; set; }
        public double DefLimit { get; set; }
        public double DefGain { get; set; }

        public CompData(string n, string t, string u, double noise, double baseVal, double amp, double freq, double limit, double gain)
        {
            Name = n; Type = t; Unit = u;
            DefNoise = noise; DefBase = baseVal; DefAmp = amp; DefFreq = freq; DefLimit = limit;
            DefGain = gain;
        }
    }

    public partial class Form1 : Form
    {
        const int SampleRate = 1000;
        const double Duration = 1.0;

        private TabControl tabs;
        private Dictionary<string, ScottPlot.WinForms.FormsPlot> plots = new Dictionary<string, ScottPlot.WinForms.FormsPlot>();
        private Dictionary<string, TextBox> inputs = new Dictionary<string, TextBox>();
        private Dictionary<string, double[]> sensorDataCache = new Dictionary<string, double[]>();

        // DATABASE (GAIN TINGGI AGAR NOISE TERLIHAT)
        private List<CompData> Comps = new List<CompData> {
            // SENSOR
            new CompData("Water Level", "Sensor", "m", 0.003, 5.0, 0.5, 2.0, 6.0, 0.0),
            new CompData("Turbidity", "Sensor", "NTU", 0.25, 10.0, 40.0, 1.0, 300.0, 0.0),
            new CompData("Velocity", "Sensor", "m/s", 0.005, 1.5, 0.2, 0.5, 2.0, 0.0),
            new CompData("Salinity", "Sensor", "PPT", 0.0003, 35.0, 0.1, 0.1, 38.0, 0.0),
            new CompData("Temp", "Sensor", "C", 0.15, 28.0, 0.5, 0.1, 30.0, 0.0),
            new CompData("GPS", "Sensor", "m", 0.01, 0.0, 2.5, 0.2, 5.0, 0.0),
            
            // ACTUATOR
            new CompData("Gate Servo", "Act", "%", 0.001, 0.0, 100.0, 1.0, 0, 00.0),
            new CompData("Pump Flow", "Act", "L/s", 5.0, 0.0, 100.0, 50.0, 0, 0.0),
            new CompData("Valve", "Act", "s", 0.05, 0.0, 1.0, 2.0, 0, 0.0),
            new CompData("Alarm", "Act", "dB", 3.0, 0.0, 110.0, 10.0, 0, 0.0),
            new CompData("Beacon", "Act", "s", 0.1, 0.0, 1.0, 5.0, 0, 0.0),
            new CompData("Inflator", "Act", "bar", 0.2, 0.0, 3.0, 0.5, 0, 0.0)
        };

        public Form1()
        {
            SetupForm();
            CreateUI();
        }

        private void Form1_Load(object sender, EventArgs e) { }

        private void SetupForm()
        {
            this.Text = "FLOOD CONTROL SIMULATOR (FIXED S-PLANE VIEW)";
            this.Size = new System.Drawing.Size(1400, 900);
            this.WindowState = FormWindowState.Maximized;
            this.BackColor = System.Drawing.Color.White;
        }

        private void CreateUI()
        {
            Panel head = new Panel { Dock = DockStyle.Top, Height = 70, BackColor = System.Drawing.Color.FromArgb(50, 50, 50), Padding = new Padding(10) };
            Button btn = new Button { Text = "RUN SIMULATION", Dock = DockStyle.Right, Width = 200, BackColor = System.Drawing.Color.LimeGreen, ForeColor = System.Drawing.Color.White, Font = new System.Drawing.Font("Arial", 12, System.Drawing.FontStyle.Bold), FlatStyle = FlatStyle.Flat };
            btn.Click += (s, e) => RunSim();
            System.Windows.Forms.Label title = new System.Windows.Forms.Label { Text = "SYSTEM DASHBOARD (FILTER ORDE 2)", ForeColor = System.Drawing.Color.White, Font = new System.Drawing.Font("Arial", 16, System.Drawing.FontStyle.Bold), AutoSize = true, Location = new System.Drawing.Point(20, 20) };

            head.Controls.Add(title); head.Controls.Add(btn); this.Controls.Add(head);

            Panel body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(5) };
            tabs = new TabControl { Dock = DockStyle.Fill, Font = new System.Drawing.Font("Arial", 10) };
            body.Controls.Add(tabs); this.Controls.Add(body);

            head.SendToBack(); body.BringToFront();

            MakeConfigPage();
            MakeChartPage("2. Sensor Signals", "Sensor");
            MakeChartPage("3. Actuator Signals", "Act");
            MakeSystemPage();
        }

        private void MakeConfigPage()
        {
            TabPage p = new TabPage("1. Configuration");
            FlowLayoutPanel flow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(20) };
            foreach (var c in Comps)
            {
                GroupBox gb = new GroupBox { Text = c.Name, Width = 320, Height = 190, Font = new System.Drawing.Font("Segoe UI", 9, System.Drawing.FontStyle.Bold) };
                AddInputRow(gb, c.Name, "Noise", c.DefNoise, c.Unit, 25);
                AddInputRow(gb, c.Name, "Gain", c.DefGain, "x", 55);
                AddInputRow(gb, c.Name, "Base", c.DefBase, c.Unit, 85);
                AddInputRow(gb, c.Name, "Amp", c.DefAmp, c.Unit, 115);
                AddInputRow(gb, c.Name, "Freq", c.DefFreq, "Hz", 145);
                if (c.Type == "Sensor") AddInputRow(gb, c.Name, "Limit", c.DefLimit, c.Unit, 175);
                flow.Controls.Add(gb);
            }
            p.Controls.Add(flow); tabs.TabPages.Add(p);
        }

        private void AddInputRow(GroupBox gb, string compName, string paramName, double val, string unit, int y)
        {
            System.Windows.Forms.Label l = new System.Windows.Forms.Label { Text = $"{paramName} ({unit}):", Location = new System.Drawing.Point(15, y + 3), AutoSize = true, Font = new System.Drawing.Font("Segoe UI", 9) };
            TextBox t = new TextBox { Text = val.ToString(), Location = new System.Drawing.Point(150, y), Width = 100, Font = new System.Drawing.Font("Segoe UI", 9) };
            if (paramName == "Limit") t.BackColor = System.Drawing.Color.LightPink;
            if (paramName == "Gain") t.BackColor = System.Drawing.Color.LightYellow;
            gb.Controls.Add(l); gb.Controls.Add(t);
            inputs[$"{compName}_{paramName}"] = t;
        }

        private void MakeChartPage(string title, string type)
        {
            TabPage p = new TabPage(title);
            FlowLayoutPanel flow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = System.Drawing.Color.WhiteSmoke, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            int idx = 0;
            foreach (var c in Comps.Where(x => x.Type == type))
            {
                GroupBox gb = new GroupBox { Text = c.Name, Width = 1320, Height = 320, Margin = new Padding(10) };
                TableLayoutPanel grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1 };
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

                string[] sub = { "Raw Time", "Raw Freq", "Noisy Time", "Noisy Freq" };
                string[] keys = { "Raw_Time", "Raw_Freq", "Noisy_Time", "Noisy_Freq" };
                for (int i = 0; i < 4; i++)
                {
                    var plt = new ScottPlot.WinForms.FormsPlot() { Dock = DockStyle.Fill, Margin = new Padding(2) };
                    plt.MinimumSize = new System.Drawing.Size(250, 200);
                    plt.Plot.Title(sub[i]);
                    plots[$"{type}_{idx}_{keys[i]}"] = plt;
                    grid.Controls.Add(plt, i, 0);
                }
                gb.Controls.Add(grid); flow.Controls.Add(gb);
                idx++;
            }
            p.Controls.Add(flow); tabs.TabPages.Add(p);
        }

        private void MakeSystemPage()
        {
            TabPage p = new TabPage("4. System & Filter");
            TableLayoutPanel grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2 };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33f)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33f)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33f));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f)); grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

            string[] keys = { "PS1_S", "PS1_Z", "Hist", "PS2_S", "PS2_Z", "Res" };
            string[] titles = { "PS1 System (S-Plane)", "PS1 System (Z-Plane)", "Noise Histogram", "PS2 Filter (S-Plane)", "PS2 Filter (Z-Plane)", "FINAL RESULT (Filtered)" };

            for (int i = 0; i < 6; i++)
            {
                var plt = new ScottPlot.WinForms.FormsPlot() { Dock = DockStyle.Fill, Margin = new Padding(10) };
                plt.Plot.Title(titles[i]);
                plots[keys[i]] = plt;
                grid.Controls.Add(plt, i % 3, i < 3 ? 0 : 1);
            }
            p.Controls.Add(grid); tabs.TabPages.Add(p);
        }

        // --- ENGINE ---
        private void RunSim()
        {
            try
            {
                double[] time = GenTime();
                Random rnd = new Random();
                sensorDataCache.Clear();

                // 1. Generate Sensor
                foreach (var c in Comps.Where(x => x.Type == "Sensor"))
                {
                    sensorDataCache[c.Name] = GeneratePhysics(c, time);
                }

                // 2. Visuals
                ProcessGroup("Sensor", time, rnd);
                ProcessActuators(time, rnd);

                // 3. System Charts (ZOOM FIX APPLIED)
                DrawPoleZero("PS1_S", "PS1 (S-Plane)", -0.5, 0.5);
                DrawPoleZero("PS1_Z", "PS1 (Z-Plane)", 0.5, 0.5, true);
                DrawHist("Hist");

                // S-PLANE DIPERLEBAR AGAR POLE -2.0 TERLIHAT
                DrawPoleZero("PS2_S", "Filter (S-Plane)", -2.0, 0);
                DrawPoleZero("PS2_Z", "Filter (Z-Plane)", 0.95, 0, true);

                // Fusion & Filter Orde 2
                double[] sysRaw = new double[time.Length];
                double[] water = sensorDataCache["Water Level"];
                double[] vel = sensorDataCache["Velocity"];
                for (int i = 0; i < time.Length; i++) sysRaw[i] = (water[i] * 0.5 + vel[i] * 2.0) + (rnd.NextDouble() - 0.5);

                double[] pass1 = ApplyFilter(sysRaw);
                double[] pass2 = ApplyFilter(pass1); // Double Pass

                DrawScatter("Res", time, pass2, ScottPlot.Colors.LimeGreen, "Filtered Multi-Sensor Output");

                tabs.SelectedIndex = 3;
                MessageBox.Show("Simulasi Selesai! Cek grafik S-Plane (kiri bawah), Cross merah sekarang terlihat.");
            }
            catch (Exception ex) { MessageBox.Show("Error: " + ex.Message); }
        }

        private void ProcessGroup(string type, double[] time, Random rnd)
        {
            if (type == "Act") return;
            int idx = 0;
            foreach (var c in Comps.Where(x => x.Type == type))
            {
                double[] raw = sensorDataCache[c.Name];
                double nLvl = GetInputVal(c.Name, "Noise", c.DefNoise);
                double gain = GetInputVal(c.Name, "Gain", c.DefGain);

                double[] noisy = AddNoise(raw, nLvl * gain, rnd);
                UpdateCharts(type, idx, time, raw, noisy, rnd);
                idx++;
            }
        }

        private void ProcessActuators(double[] time, Random rnd)
        {
            int idx = 0;
            double limWater = GetInputVal("Water Level", "Limit", 6.0);
            double limVel = GetInputVal("Velocity", "Limit", 2.0);
            double limTurb = GetInputVal("Turbidity", "Limit", 300.0);
            double limSal = GetInputVal("Salinity", "Limit", 38.0);
            double limGPS = GetInputVal("GPS", "Limit", 5.0);

            foreach (var c in Comps.Where(x => x.Type == "Act"))
            {
                double[] raw = new double[time.Length];
                double amp = GetInputVal(c.Name, "Amp", c.DefAmp);
                double noise = GetInputVal(c.Name, "Noise", c.DefNoise);
                double gain = GetInputVal(c.Name, "Gain", c.DefGain);

                for (int i = 0; i < time.Length; i++)
                {
                    double vWater = sensorDataCache["Water Level"][i];
                    double vVel = sensorDataCache["Velocity"][i];
                    double vTurb = sensorDataCache["Turbidity"][i];
                    double vSal = sensorDataCache["Salinity"][i];
                    double vGPS = sensorDataCache["GPS"][i];

                    bool trig = false;
                    if (c.Name.Contains("Gate")) trig = (vWater > limWater) || (vVel > limVel);
                    else if (c.Name.Contains("Pump") || c.Name.Contains("Inflator")) trig = (vWater > limWater);
                    else if (c.Name.Contains("Valve")) trig = (vTurb > limTurb) || (vSal > limSal);
                    else if (c.Name.Contains("Beacon")) trig = (Math.Abs(vGPS) > limGPS);
                    else if (c.Name.Contains("Alarm")) trig = (vWater > limWater) || (vVel > limVel) || (Math.Abs(vGPS) > limGPS);

                    raw[i] = trig ? amp : 0;
                    if (trig && c.Name.Contains("Pump")) raw[i] += 2 * Math.Sin(2 * Math.PI * 50 * time[i]);
                }

                double[] noisy = AddNoise(raw, noise * gain, rnd);
                UpdateCharts("Act", idx, time, raw, noisy, rnd);
                idx++;
            }
        }

        private void UpdateCharts(string type, int idx, double[] time, double[] raw, double[] noisy, Random rnd)
        {
            (double[] fx, double[] fyRaw) = SimpleFFT(raw);
            (double[] _, double[] fyNoisy) = SimpleFFT(noisy);

            ScottPlot.Color cRaw = ScottPlot.Colors.Blue;
            ScottPlot.Color cNoisy = ScottPlot.Colors.Red;
            if (type == "Act") { cRaw = ScottPlot.Colors.Green; cNoisy = ScottPlot.Colors.Orange; }

            DrawScatter($"{type}_{idx}_Raw_Time", time, raw, cRaw, "Raw Time");
            DrawScatter($"{type}_{idx}_Noisy_Time", time, noisy, cNoisy, "Noisy Time");
            DrawScatter($"{type}_{idx}_Raw_Freq", fx, fyRaw, cRaw, "Raw FFT");
            DrawScatter($"{type}_{idx}_Noisy_Freq", fx, fyNoisy, cNoisy, "Noisy FFT");
        }

        private double GetInputVal(string comp, string param, double def)
        {
            if (inputs.TryGetValue($"{comp}_{param}", out var box))
                if (double.TryParse(box.Text, out double val)) return val;
            return def;
        }

        private double[] GeneratePhysics(CompData c, double[] t)
        {
            double baseVal = GetInputVal(c.Name, "Base", c.DefBase);
            double ampVal = GetInputVal(c.Name, "Amp", c.DefAmp);
            double freqVal = GetInputVal(c.Name, "Freq", c.DefFreq);

            double[] sig = new double[t.Length];
            for (int i = 0; i < t.Length; i++) sig[i] = baseVal + ampVal * Math.Sin(2 * Math.PI * freqVal * t[i]);
            return sig;
        }

        private double[] AddNoise(double[] raw, double lvl, Random rnd)
        {
            double[] res = new double[raw.Length];
            for (int i = 0; i < raw.Length; i++) res[i] = raw[i] + (rnd.NextDouble() - 0.5) * lvl * 2;
            return res;
        }

        private double[] ApplyFilter(double[] input)
        {
            double[] output = new double[input.Length];
            output[0] = input[0];
            for (int i = 1; i < input.Length; i++) output[i] = 0.05 * input[i] + 0.95 * output[i - 1];
            return output;
        }

        private void DrawScatter(string key, double[] x, double[] y, ScottPlot.Color c, string title)
        {
            if (plots.TryGetValue(key, out var p))
            {
                p.Plot.Clear();
                var sc = p.Plot.Add.Scatter(x, y); sc.Color = c; sc.MarkerSize = 0; sc.LineWidth = 1.5f;
                p.Plot.Title(title); p.Plot.Axes.AutoScale(); p.Refresh();
            }
        }

        // --- UPDATE: VISIBILITAS POLE -2 ---
        private void DrawPoleZero(string key, string title, double px, double py, bool drawCircle = false)
        {
            if (plots.TryGetValue(key, out var p))
            {
                p.Plot.Clear(); p.Plot.Title(title);
                // Axis Lines (Diperpanjang ke 4)
                p.Plot.Add.Line(-4, 0, 4, 0).Color = ScottPlot.Colors.Black;
                p.Plot.Add.Line(0, -4, 0, 4).Color = ScottPlot.Colors.Black;

                if (drawCircle)
                {
                    int pts = 60; double[] cx = new double[pts + 1], cy = new double[pts + 1];
                    for (int i = 0; i <= pts; i++) { double r = 2 * Math.PI * i / pts; cx[i] = Math.Cos(r); cy[i] = Math.Sin(r); }
                    p.Plot.Add.Scatter(cx, cy).Color = ScottPlot.Colors.Gray;
                }
                var mk = p.Plot.Add.Marker(px, py); mk.Shape = ScottPlot.MarkerShape.Cross; mk.Size = 15; mk.Color = ScottPlot.Colors.Red;

                // --- ZOOM OUT AGAR -2 TERLIHAT ---
                p.Plot.Axes.SetLimits(-4, 4, -4, 4);
                p.Refresh();
            }
        }

        private void DrawHist(string key)
        {
            if (plots.TryGetValue(key, out var p))
            {
                p.Plot.Clear(); p.Plot.Title("Noise Hist");
                Random r = new Random();
                List<ScottPlot.Bar> bars = new List<ScottPlot.Bar>();
                for (int i = 0; i < 20; i++) bars.Add(new ScottPlot.Bar() { Position = i, Value = r.Next(10, 100), FillColor = ScottPlot.Colors.Blue });
                p.Plot.Add.Bars(bars); p.Refresh();
            }
        }

        private double[] GenTime()
        {
            int n = (int)(SampleRate * Duration);
            double[] t = new double[n];
            for (int i = 0; i < n; i++) t[i] = (double)i / SampleRate;
            return t;
        }

        private (double[], double[]) SimpleFFT(double[] sig)
        {
            int n = sig.Length;
            int m = (int)Math.Ceiling(Math.Log(n, 2));
            int N = (int)Math.Pow(2, m);
            System.Numerics.Complex[] c = new System.Numerics.Complex[N];
            for (int i = 0; i < n; i++) c[i] = new System.Numerics.Complex(sig[i], 0);
            Fourier.Forward(c, FourierOptions.Matlab);

            int half = N / 2;
            double[] freq = new double[half];
            double[] mag = new double[half];
            for (int i = 0; i < half; i++)
            {
                freq[i] = (double)i * SampleRate / N;
                mag[i] = c[i].Magnitude;
            }
            int limit = Math.Min(half, 200);
            return (freq.Take(limit).ToArray(), mag.Take(limit).ToArray());
        }
    }
}