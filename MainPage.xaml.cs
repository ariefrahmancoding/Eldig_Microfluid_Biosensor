using System.Globalization;
using System.IO.Ports;
using Microsoft.Maui.Graphics;

namespace EldigMauiApp;

public partial class MainPage : ContentPage
{
    private const int MaxSamples = 80;

    private SerialPort? _serial;
    private bool _isConnected;
    private bool _isUpdatingUi = true;
    private bool _isPaused;
    private IDispatcherTimer? _chartTimer;

    private string _activePresetStatus = "10100000";
    private int _activePresetNum = 1;
    private double _lastP1 = 0.01;

    private double _curW = 200, _curL = 1200, _curT = 27;
    private int _curP = 1, _curV = 0, _curB = 0;

    private double _filtW = 200, _filtL = 1200, _filtT = 27;
    private const double FilterAlpha = 0.25;

    private readonly List<double> _wRawBuf = new();
    private readonly List<double> _wFiltBuf = new();
    private readonly List<double> _lRawBuf = new();
    private readonly List<double> _lFiltBuf = new();
    private readonly List<double> _tRawBuf = new();
    private readonly List<double> _tFiltBuf = new();

    private readonly List<int> _pBuf = new();
    private readonly List<int> _vBuf = new();
    private readonly List<int> _bBuf = new();

    private readonly SensorWaveformDrawable _sensorDrawable;
    private readonly ActuatorTimingDrawable _actuatorDrawable;
    private readonly QuantumBarDrawable _quantumBarDrawable;

    public MainPage()
    {
        if (Application.Current != null)
        {
            Application.Current.UserAppTheme = AppTheme.Light;
        }

        InitializeComponent();

        _sensorDrawable = new SensorWaveformDrawable(_wRawBuf, _wFiltBuf, _lRawBuf, _lFiltBuf, _tRawBuf, _tFiltBuf);
        _actuatorDrawable = new ActuatorTimingDrawable(_pBuf, _vBuf, _bBuf);
        _quantumBarDrawable = new QuantumBarDrawable();

        SensorGraphView.Drawable = _sensorDrawable;
        ActuatorGraphView.Drawable = _actuatorDrawable;
        QuantumBarView.Drawable = _quantumBarDrawable;

        LoadPorts();
        SeedBuffers(200, 1200, 27, 1, 0, 0);
        ApplyScenario(1, pushImmediately: false);
        _isUpdatingUi = false;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_chartTimer == null)
        {
            _chartTimer = Dispatcher.CreateTimer();
            _chartTimer.Interval = TimeSpan.FromMilliseconds(150);
            _chartTimer.Tick += OnChartTick;
        }
        if (!_chartTimer.IsRunning)
        {
            _chartTimer.Start();
        }
    }

    protected override void OnDisappearing()
    {
        _chartTimer?.Stop();
        DisconnectSerial();
        base.OnDisappearing();
    }

    private void SeedBuffers(double w, double l, double t, int p, int v, int b)
    {
        _wRawBuf.Clear(); _wFiltBuf.Clear();
        _lRawBuf.Clear(); _lFiltBuf.Clear();
        _tRawBuf.Clear(); _tFiltBuf.Clear();
        _pBuf.Clear(); _vBuf.Clear(); _bBuf.Clear();

        _filtW = w; _filtL = l; _filtT = t;

        for (int i = 0; i < MaxSamples; i++)
        {
            _wRawBuf.Add(w); _wFiltBuf.Add(w);
            _lRawBuf.Add(l); _lFiltBuf.Add(l);
            _tRawBuf.Add(t); _tFiltBuf.Add(t);
            _pBuf.Add(p); _vBuf.Add(v); _bBuf.Add(b);
        }
    }

    private static void PushSample(List<double> list, double val)
    {
        if (list.Count >= MaxSamples) list.RemoveAt(0);
        list.Add(val);
    }

    private static void PushSample(List<int> list, int val)
    {
        if (list.Count >= MaxSamples) list.RemoveAt(0);
        list.Add(val);
    }

    private void OnChartTick(object? sender, EventArgs e)
    {
        if (_isPaused) return;

        double wSample = _curW;
        double lSample = _curL;
        double tSample = _curT;

        if (!_isConnected)
        {
            wSample = Math.Clamp(_curW + (Random.Shared.NextDouble() - 0.5) * 90.0, 0, 4095);
            lSample = Math.Clamp(_curL + (Random.Shared.NextDouble() - 0.5) * 110.0, 0, 4095);
            tSample = Math.Clamp(_curT + (Random.Shared.NextDouble() - 0.5) * 0.6, 15, 50);
        }

        _filtW = FilterAlpha * wSample + (1.0 - FilterAlpha) * _filtW;
        _filtL = FilterAlpha * lSample + (1.0 - FilterAlpha) * _filtL;
        _filtT = FilterAlpha * tSample + (1.0 - FilterAlpha) * _filtT;

        PushSample(_wRawBuf, wSample);
        PushSample(_wFiltBuf, _filtW);
        PushSample(_lRawBuf, lSample);
        PushSample(_lFiltBuf, _filtL);
        PushSample(_tRawBuf, tSample);
        PushSample(_tFiltBuf, _filtT);

        PushSample(_pBuf, _curP);
        PushSample(_vBuf, _curV);
        PushSample(_bBuf, _curB);

        SensorGraphView.Invalidate();
        ActuatorGraphView.Invalidate();
    }

    private void OnTogglePauseClicked(object? sender, EventArgs e)
    {
        _isPaused = !_isPaused;
        BtnPause.Text = _isPaused ? "Lanjut" : "Pause";
        BtnPause.BackgroundColor = Color.FromArgb(_isPaused ? "#2563EB" : "#F1F5F9");
        BtnPause.TextColor = Color.FromArgb(_isPaused ? "#FFFFFF" : "#334155");
    }

    private void OnClearGraphClicked(object? sender, EventArgs e)
    {
        SeedBuffers(_curW, _curL, _curT, _curP, _curV, _curB);
        SensorGraphView.Invalidate();
        ActuatorGraphView.Invalidate();
    }

    private void SetStatusBadge(string text, string bgHex, string fgHex)
    {
        LblStatus.Text = text;
        LblStatus.TextColor = Color.FromArgb(fgHex);
        StatusBadge.BackgroundColor = Color.FromArgb(bgHex);
    }

    private void LoadPorts()
    {
        List<string> ports;
        try
        {
            ports = SerialPort.GetPortNames().OrderBy(p => p).ToList();
        }
        catch
        {
            ports = new List<string>();
        }

        if (ports.Count == 0)
        {
            ports.Add("Tidak ada COM");
        }

        PortPicker.ItemsSource = ports;
        PortPicker.SelectedIndex = 0;
    }

    private void OnRefreshPortsClicked(object? sender, EventArgs e)
    {
        LoadPorts();
        SetStatusBadge("● Daftar port COM diperbarui", "#F1F5F9", "#334155");
    }

    private void OnToggleConnectClicked(object? sender, EventArgs e)
    {
        if (_isConnected)
        {
            DisconnectSerial();
            return;
        }

        var selectedPort = PortPicker.SelectedItem?.ToString();
        if (string.IsNullOrWhiteSpace(selectedPort) || selectedPort.StartsWith("Tidak ada"))
        {
            SetStatusBadge("● CH340 belum terdeteksi — Mode Simulasi", "#FEE2E2", "#B91C1C");
            return;
        }

        try
        {
            _serial = new SerialPort(selectedPort, 115200)
            {
                ReadTimeout = 500,
                NewLine = "\n"
            };
            _serial.DataReceived += Serial_DataReceived;
            _serial.Open();

            _isConnected = true;
            BtnConnect.Text = "Putuskan";
            BtnConnect.BackgroundColor = Color.FromArgb("#DC2626");
            SetStatusBadge($"● Live Serial: {selectedPort} (115200 bps)", "#DCFCE7", "#15803D");
        }
        catch (Exception ex)
        {
            SetStatusBadge($"● Gagal buka {selectedPort}: {ex.Message}", "#FEE2E2", "#B91C1C");
        }
    }

    private void DisconnectSerial()
    {
        try
        {
            if (_serial != null)
            {
                _serial.DataReceived -= Serial_DataReceived;
                if (_serial.IsOpen) _serial.Close();
                _serial.Dispose();
                _serial = null;
            }
        }
        catch { }

        _isConnected = false;
        BtnConnect.Text = "Hubungkan";
        BtnConnect.BackgroundColor = Color.FromArgb("#2563EB");
        SetStatusBadge("● Mode Simulasi (CH340 Belum Terhubung)", "#F1F5F9", "#334155");
    }

    private void Serial_DataReceived(object sender, SerialDataReceivedEventArgs e)
    {
        if (_serial == null || !_serial.IsOpen) return;

        try
        {
            string raw = _serial.ReadLine().Trim();
            if (!raw.StartsWith("W:") || !raw.Contains(",S:")) return;

            var dict = new Dictionary<string, string>();
            foreach (var part in raw.Split(','))
            {
                var kv = part.Split(':');
                if (kv.Length == 2) dict[kv[0].Trim()] = kv[1].Trim();
            }

            double.TryParse(dict.GetValueOrDefault("W", "0"), NumberStyles.Any, CultureInfo.InvariantCulture, out double w);
            double.TryParse(dict.GetValueOrDefault("L", "0"), NumberStyles.Any, CultureInfo.InvariantCulture, out double l);
            double.TryParse(dict.GetValueOrDefault("T", "27"), NumberStyles.Any, CultureInfo.InvariantCulture, out double t);
            string s = dict.GetValueOrDefault("S", "11000000");
            int.TryParse(dict.GetValueOrDefault("P", "0"), out int p);
            int.TryParse(dict.GetValueOrDefault("V", "0"), out int v);
            int.TryParse(dict.GetValueOrDefault("B", "0"), out int b);

            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    _isUpdatingUi = true;
                    SliderW.Value = Math.Clamp(w, SliderW.Minimum, SliderW.Maximum);
                    SliderL.Value = Math.Clamp(l, SliderL.Minimum, SliderL.Maximum);
                    SliderT.Value = Math.Clamp(t, SliderT.Minimum, SliderT.Maximum);
                }
                finally
                {
                    _isUpdatingUi = false;
                }

                _curW = w; _curL = l; _curT = t;
                _curP = p; _curV = v; _curB = b;
                _activePresetStatus = s;
                _activePresetNum = 0;
                UpdateDisplay(w, l, t, s, p, v, b);
            });
        }
        catch { }
    }

    private void OnScenario1Clicked(object? sender, EventArgs e) => ApplyScenario(1, pushImmediately: true);
    private void OnScenario2Clicked(object? sender, EventArgs e) => ApplyScenario(2, pushImmediately: true);
    private void OnScenario3Clicked(object? sender, EventArgs e) => ApplyScenario(3, pushImmediately: true);

    private void ApplyScenario(int scenario, bool pushImmediately)
    {
        _activePresetNum = scenario;
        double w, l, t;
        int p, v, b;

        switch (scenario)
        {
            case 1:
                w = 200; l = 1200; t = 27;
                _activePresetStatus = "10100000";
                p = 1; v = 0; b = 0;
                break;
            case 2:
                w = 2500; l = 3850; t = 30;
                _activePresetStatus = "11101111";
                p = 0; v = 1; b = 0;
                break;
            default:
                w = 2800; l = 3950; t = 34;
                _activePresetStatus = "11111111";
                p = 0; v = 1; b = 1;
                break;
        }

        _curW = w; _curL = l; _curT = t;
        _curP = p; _curV = v; _curB = b;

        try
        {
            _isUpdatingUi = true;
            SliderW.Value = w;
            SliderL.Value = l;
            SliderT.Value = t;
        }
        finally
        {
            _isUpdatingUi = false;
        }

        UpdateDisplay(w, l, t, _activePresetStatus, p, v, b);

        if (pushImmediately && !_isPaused)
        {
            OnChartTick(this, EventArgs.Empty);
        }
    }

    private void OnSensorSliderChanged(object? sender, ValueChangedEventArgs e)
    {
        if (_isUpdatingUi || LblWVal is null || LblLVal is null || LblTVal is null) return;

        _activePresetNum = 0;

        double w = Math.Round(SliderW.Value);
        double l = Math.Round(SliderL.Value);
        double t = Math.Round(SliderT.Value);

        int wOk = w > 600 ? 1 : 0;
        int lDark = l > 3600 ? 1 : 0;
        int tHigh = t >= 31 ? 1 : 0;

        int p = wOk == 0 ? 1 : 0;
        int v = lDark;
        int b = ((wOk == 0 && tHigh == 1) || (lDark == 1 && tHigh == 1)) ? 1 : 0;

        _curW = w; _curL = l; _curT = t;
        _curP = p; _curV = v; _curB = b;
        _activePresetStatus = $"1{wOk}1{tHigh}{lDark}{lDark}{lDark}{lDark}";

        UpdateDisplay(w, l, t, _activePresetStatus, p, v, b);
    }

    private static void StyleActuatorBox(Border box, Label label, bool active, string text, string activeHex)
    {
        if (active)
        {
            var c = Color.FromArgb(activeHex);
            box.BackgroundColor = c;
            box.Stroke = new SolidColorBrush(c);
            label.TextColor = Colors.White;
        }
        else
        {
            box.BackgroundColor = Color.FromArgb("#F8FAFC");
            box.Stroke = new SolidColorBrush(Color.FromArgb("#CBD5E1"));
            label.TextColor = Color.FromArgb("#64748B");
        }
        label.Text = text;
    }

    private static void StyleScenarioBtn(Button btn, bool active)
    {
        btn.BackgroundColor = Color.FromArgb(active ? "#2563EB" : "#F1F5F9");
        btn.TextColor = Color.FromArgb(active ? "#FFFFFF" : "#334155");
    }

    private void UpdateDisplay(double w, double l, double t, string sBits, int p, int v, int b)
    {
        int wInt = (int)Math.Round(w);
        int lInt = (int)Math.Round(l);
        int tInt = (int)Math.Round(t);

        int wOk = wInt > 600 ? 1 : 0;
        int lDark = lInt > 3600 ? 1 : 0;
        int tHigh = tInt >= 31 ? 1 : 0;

        LblWVal.Text = wInt.ToString();
        LblLVal.Text = lInt.ToString();
        LblTVal.Text = $"{tInt} C";

        LblLcd1.Text = $"S:{sBits} T:{tInt:00}C";
        LblLcd2.Text = $"P:{p} V:{v} B:{b} L:{lDark} ";

        StyleScenarioBtn(BtnS1, _activePresetNum == 1);
        StyleScenarioBtn(BtnS2, _activePresetNum == 2);
        StyleScenarioBtn(BtnS3, _activePresetNum == 3);

        StyleActuatorBox(BoxPump, LblPump, p == 1, p == 1 ? "POMPA\nON" : "POMPA\nOFF", "#2563EB");
        StyleActuatorBox(BoxServo, LblServo, v == 1, v == 1 ? "SERVO\nPUTAR" : "SERVO\nDIAM", "#334155");
        StyleActuatorBox(BoxBuzzer, LblBuzzer, b == 1, b == 1 ? "BUZZER\nBUNYI" : "BUZZER\nOFF", "#DC2626");

        LblClassicVector.Text = $"Input: W_ok={wOk} (W>600) | L_dark={lDark} (L>3600) | T_high={tHigh} (T>=31C)";
        RowS1.BackgroundColor = Color.FromArgb(_activePresetNum == 1 ? "#EFF6FF" : "#F8FAFC");
        RowS2.BackgroundColor = Color.FromArgb(_activePresetNum == 2 ? "#EFF6FF" : "#F8FAFC");
        RowS3.BackgroundColor = Color.FromArgb(_activePresetNum == 3 ? "#EFF6FF" : "#F8FAFC");

        double p1 = 1.0 / (1.0 + Math.Exp(-(lInt - 3600.0) / 150.0));
        double p0 = 1.0 - p1;
        double alpha = Math.Sqrt(p0);
        double beta = Math.Sqrt(p1);
        _lastP1 = p1;

        LblQuantumState.Text = $"|ψ⟩ = {alpha:F3}|0⟩ + {beta:F3}|1⟩";
        LblP0.Text = $"P(|0⟩) {p0 * 100:F1}%";
        LblP1.Text = $"{p1 * 100:F1}% P(|1⟩)";
        LblNorm.Text = $"|α|²+|β|² = {(alpha * alpha + beta * beta):F3}";

        _quantumBarDrawable.P0 = p0;
        QuantumBarView.Invalidate();

        int targetOut = tHigh ^ (wOk & lDark);
        int recoveredC = targetOut ^ (wOk & lDark);

        LblToffoliIn.Text = $"In: ({wOk},{lDark},{tHigh}) → Out: ({wOk},{lDark},{targetOut})";
        LblToffoliInv.Text = $"Inverse: ({wOk},{lDark},{recoveredC}) ✓ Reversibel";
    }

    private void OnMeasureQuantumClicked(object? sender, EventArgs e)
    {
        int measured = Random.Shared.NextDouble() < _lastP1 ? 1 : 0;
        LblCollapse.Text = measured == 1 ? "→ |1⟩ (Keruh)" : "→ |0⟩ (Aman)";
        LblCollapse.TextColor = Color.FromArgb(measured == 1 ? "#DC2626" : "#2563EB");
    }
}

// === DRAWABLE 1: GRAFIK SINYAL SENSOR (TEMA CERAH MINIMALIS) ===
public sealed class SensorWaveformDrawable : IDrawable
{
    private readonly List<double> _wRaw, _wFilt, _lRaw, _lFilt, _tRaw, _tFilt;

    public SensorWaveformDrawable(
        List<double> wRaw, List<double> wFilt,
        List<double> lRaw, List<double> lFilt,
        List<double> tRaw, List<double> tFilt)
    {
        _wRaw = wRaw; _wFilt = wFilt;
        _lRaw = lRaw; _lFilt = lFilt;
        _tRaw = tRaw; _tFilt = tFilt;
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        float w = dirtyRect.Width;
        float h = dirtyRect.Height;
        if (w < 40 || h < 60) return;

        canvas.Antialias = true;
        canvas.FillColor = Colors.White;
        canvas.FillRectangle(dirtyRect);

        canvas.StrokeColor = Color.FromArgb("#F1F5F9");
        canvas.StrokeSize = 1;
        for (int i = 1; i < 8; i++)
        {
            float gx = w * i / 8f;
            canvas.DrawLine(gx, 0, gx, h);
        }

        float laneH = h / 3f;
        DrawLane(canvas, 0, laneH, w, _wRaw, _wFilt, 0, 4095, 600,
            Color.FromArgb("#2563EB"), "Water Level (PA0)", "th:600");
        DrawLane(canvas, laneH, laneH, w, _lRaw, _lFilt, 0, 4095, 3600,
            Color.FromArgb("#475569"), "LDR + RC (PA1)", "th:3600");
        DrawLane(canvas, laneH * 2, laneH, w, _tRaw, _tFilt, 15, 50, 31,
            Color.FromArgb("#DC2626"), "Suhu DS18B20 (PB0)", "th:31°C");
    }

    private static void DrawLane(
        ICanvas canvas, float top, float laneH, float width,
        List<double> raw, List<double> filt,
        double minVal, double maxVal, double threshold,
        Color color, string title, string thLabel)
    {
        float padTop = 16f;
        float padBot = 6f;
        float plotH = Math.Max(10f, laneH - padTop - padBot);
        float left = 8f;
        float right = width - 8f;
        float plotW = right - left;

        canvas.StrokeColor = Color.FromArgb("#E2E8F0");
        canvas.StrokeSize = 1;
        canvas.DrawLine(0, top + laneH, width, top + laneH);

        float thNorm = (float)((threshold - minVal) / (maxVal - minVal));
        float thY = top + padTop + plotH * (1f - thNorm);
        canvas.StrokeColor = color.WithAlpha(0.45f);
        canvas.StrokeSize = 1;
        canvas.StrokeDashPattern = new float[] { 4, 4 };
        canvas.DrawLine(left, thY, right, thY);
        canvas.StrokeDashPattern = null;

        DrawCurve(canvas, raw, left, top + padTop, plotW, plotH, minVal, maxVal, color.WithAlpha(0.28f), 1.0f);
        DrawCurve(canvas, filt, left, top + padTop, plotW, plotH, minVal, maxVal, color, 1.9f);

        double lastVal = filt.Count > 0 ? filt[^1] : minVal;
        string unitVal = title.Contains("Suhu") ? $"{lastVal:F1}°C" : $"{lastVal:F0}";

        canvas.Font = Microsoft.Maui.Graphics.Font.Default;
        canvas.FontSize = 9.5f;
        canvas.FontColor = color;
        canvas.DrawString(title, left, top + 1, 180, 14,
            Microsoft.Maui.Graphics.HorizontalAlignment.Left,
            Microsoft.Maui.Graphics.VerticalAlignment.Center);

        canvas.FontColor = Color.FromArgb("#64748B");
        canvas.DrawString($"{thLabel}  •  {unitVal}", width - 135, top + 1, 127, 14,
            Microsoft.Maui.Graphics.HorizontalAlignment.Right,
            Microsoft.Maui.Graphics.VerticalAlignment.Center);
    }

    private static void DrawCurve(
        ICanvas canvas, List<double> data, float left, float top, float plotW, float plotH,
        double minVal, double maxVal, Color color, float strokeSize)
    {
        if (data.Count < 2) return;

        var path = new PathF();
        float stepX = plotW / (data.Count - 1);
        for (int i = 0; i < data.Count; i++)
        {
            double norm = Math.Clamp((data[i] - minVal) / (maxVal - minVal), 0.0, 1.0);
            float x = left + i * stepX;
            float y = top + plotH * (float)(1.0 - norm);
            if (i == 0) path.MoveTo(x, y);
            else path.LineTo(x, y);
        }

        canvas.StrokeColor = color;
        canvas.StrokeSize = strokeSize;
        canvas.StrokeLineJoin = LineJoin.Round;
        canvas.DrawPath(path);
    }
}

// === DRAWABLE 2: TIMING DIAGRAM AKTUATOR (TEMA CERAH MINIMALIS) ===
public sealed class ActuatorTimingDrawable : IDrawable
{
    private readonly List<int> _pBuf, _vBuf, _bBuf;

    public ActuatorTimingDrawable(List<int> pBuf, List<int> vBuf, List<int> bBuf)
    {
        _pBuf = pBuf; _vBuf = vBuf; _bBuf = bBuf;
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        float w = dirtyRect.Width;
        float h = dirtyRect.Height;
        if (w < 40 || h < 60) return;

        canvas.Antialias = true;
        canvas.FillColor = Colors.White;
        canvas.FillRectangle(dirtyRect);

        canvas.StrokeColor = Color.FromArgb("#F1F5F9");
        canvas.StrokeSize = 1;
        for (int i = 1; i < 8; i++)
        {
            float gx = w * i / 8f;
            canvas.DrawLine(gx, 0, gx, h);
        }

        float laneH = h / 3f;
        DrawLogicTrack(canvas, 0, laneH, w, _pBuf, Color.FromArgb("#2563EB"), "POMPA A1 (PA5)");
        DrawLogicTrack(canvas, laneH, laneH, w, _vBuf, Color.FromArgb("#334155"), "SERVO A2 (PA6)");
        DrawLogicTrack(canvas, laneH * 2, laneH, w, _bBuf, Color.FromArgb("#DC2626"), "BUZZER A5 (PA7)");
    }

    private static void DrawLogicTrack(
        ICanvas canvas, float top, float laneH, float width,
        List<int> data, Color color, string label)
    {
        float padTop = 18f;
        float padBot = 8f;
        float plotH = Math.Max(10f, laneH - padTop - padBot);
        float yHigh = top + padTop;
        float yLow = top + padTop + plotH;
        float left = 18f;
        float right = width - 8f;
        float plotW = right - left;

        canvas.StrokeColor = Color.FromArgb("#E2E8F0");
        canvas.StrokeSize = 1;
        canvas.DrawLine(0, top + laneH, width, top + laneH);

        canvas.StrokeColor = Color.FromArgb("#E2E8F0");
        canvas.DrawLine(left, yLow, right, yLow);

        if (data.Count >= 2)
        {
            float stepX = plotW / (data.Count - 1);
            var wavePath = new PathF();

            for (int i = 0; i < data.Count; i++)
            {
                float x = left + i * stepX;
                float y = data[i] == 1 ? yHigh : yLow;

                if (i == 0)
                {
                    wavePath.MoveTo(x, y);
                }
                else
                {
                    float prevY = data[i - 1] == 1 ? yHigh : yLow;
                    if (data[i - 1] == 1)
                    {
                        canvas.FillColor = color.WithAlpha(0.11f);
                        canvas.FillRectangle(left + (i - 1) * stepX, yHigh, stepX + 0.5f, plotH);
                    }
                    if (Math.Abs(y - prevY) > 0.5f)
                    {
                        wavePath.LineTo(x, prevY);
                    }
                    wavePath.LineTo(x, y);
                }
            }

            canvas.StrokeColor = color;
            canvas.StrokeSize = 1.9f;
            canvas.StrokeLineCap = LineCap.Square;
            canvas.DrawPath(wavePath);
        }

        canvas.Font = Microsoft.Maui.Graphics.Font.Default;
        canvas.FontSize = 9;
        canvas.FontColor = Color.FromArgb("#94A3B8");
        canvas.DrawString("1", 5, yHigh - 6, 10, 12,
            Microsoft.Maui.Graphics.HorizontalAlignment.Left,
            Microsoft.Maui.Graphics.VerticalAlignment.Center);
        canvas.DrawString("0", 5, yLow - 6, 10, 12,
            Microsoft.Maui.Graphics.HorizontalAlignment.Left,
            Microsoft.Maui.Graphics.VerticalAlignment.Center);

        int current = data.Count > 0 ? data[^1] : 0;
        canvas.FontSize = 9.5f;
        canvas.FontColor = color;
        canvas.DrawString(label, left, top + 1, 150, 14,
            Microsoft.Maui.Graphics.HorizontalAlignment.Left,
            Microsoft.Maui.Graphics.VerticalAlignment.Center);

        canvas.FontColor = current == 1 ? color : Color.FromArgb("#94A3B8");
        canvas.DrawString(current == 1 ? "HIGH (1)" : "LOW (0)", width - 78, top + 1, 70, 14,
            Microsoft.Maui.Graphics.HorizontalAlignment.Right,
            Microsoft.Maui.Graphics.VerticalAlignment.Center);
    }
}

// === DRAWABLE 3: BAR PROBABILITAS KUANTUM (SEGMENTASI RAPI) ===
public sealed class QuantumBarDrawable : IDrawable
{
    public double P0 { get; set; } = 0.99;

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        float w = dirtyRect.Width;
        float h = dirtyRect.Height;
        if (w < 10 || h < 6) return;

        canvas.Antialias = true;
        var clip = new PathF();
        clip.AppendRoundedRectangle(0, 0, w, h, h / 2f);

        canvas.SaveState();
        canvas.ClipPath(clip);

        float w0 = w * (float)Math.Clamp(P0, 0.0, 1.0);
        canvas.FillColor = Color.FromArgb("#DC2626");
        canvas.FillRectangle(0, 0, w, h);

        if (w0 > 0.5f)
        {
            canvas.FillColor = Color.FromArgb("#2563EB");
            canvas.FillRectangle(0, 0, w0, h);
        }

        if (w0 > 3f && w0 < w - 3f)
        {
            canvas.StrokeColor = Colors.White;
            canvas.StrokeSize = 2;
            canvas.DrawLine(w0, 0, w0, h);
        }

        canvas.RestoreState();
    }
}