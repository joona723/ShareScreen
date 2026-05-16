using System;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Windows.Forms;
using NAudio.Wave;
using NAudio.CoreAudioApi;
using System.Collections.Generic;

class ViewerForm : Form
{
    PictureBox box = new PictureBox();
    TrackBar volumeSlider = new TrackBar();
    ComboBox deviceBox = new ComboBox();

    TextBox ipBox = new TextBox();
    Button connectBtn = new Button();

    TcpClient videoClient;
    TcpClient audioClient;

    NetworkStream videoStream;
    NetworkStream audioStream;

    WaveOutEvent output;
    BufferedWaveProvider waveProvider;

    List<MMDevice> devices = new();

    float volume = 1f;
    bool running = false;

    public ViewerForm()
    {
        Text = "Viewer";
        Width = 1280;
        Height = 720;

        box.Dock = DockStyle.Fill;
        box.SizeMode = PictureBoxSizeMode.Zoom;

        // 🔵 TOP PANEL (IP + CONNECT + DEVICE)
        Panel topPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 40
        };

        ipBox.Width = 150;
        ipBox.Text = "127.0.0.1";

        connectBtn.Text = "Connect";
        connectBtn.Width = 100;

        deviceBox.Width = 200;

        topPanel.Controls.Add(ipBox);
        topPanel.Controls.Add(connectBtn);
        topPanel.Controls.Add(deviceBox);

        ipBox.Left = 10;
        connectBtn.Left = 170;
        deviceBox.Left = 280;

        Controls.Add(box);
        Controls.Add(volumeSlider);
        Controls.Add(topPanel);

        volumeSlider.Dock = DockStyle.Bottom;
        volumeSlider.Minimum = 0;
        volumeSlider.Maximum = 100;
        volumeSlider.Value = 100;

        volumeSlider.Scroll += (s, e) =>
        {
            volume = volumeSlider.Value / 100f;
            if (output != null)
                output.Volume = volume;
        };

        connectBtn.Click += (s, e) => Connect(ipBox.Text);

        Load += (s, e) => InitDevices();
    }

    void InitDevices()
    {
        var enumerator = new MMDeviceEnumerator();
        var list = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);

        foreach (var d in list)
        {
            devices.Add(d);
            deviceBox.Items.Add(d.FriendlyName);
        }

        if (deviceBox.Items.Count > 0)
            deviceBox.SelectedIndex = 0;
    }

    void Connect(string ip)
    {
        try
        {
            videoClient = new TcpClient(ip, 5055);
            audioClient = new TcpClient(ip, 5056);

            videoStream = videoClient.GetStream();
            audioStream = audioClient.GetStream();

            InitAudio(devices[deviceBox.SelectedIndex]);

            running = true;

            new Thread(VideoLoop) { IsBackground = true }.Start();
            new Thread(AudioLoop) { IsBackground = true }.Start();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Connection failed: " + ex.Message);
        }
    }

    void InitAudio(MMDevice device)
    {
        waveProvider = new BufferedWaveProvider(new WaveFormat(48000, 16, 2))
        {
            BufferDuration = TimeSpan.FromSeconds(2),
            DiscardOnBufferOverflow = true
        };

        output = new WaveOutEvent();
        output.DeviceNumber = GetDeviceIndex(device);
        output.Init(waveProvider);
        output.Volume = volume;
        output.Play();
    }

    int GetDeviceIndex(MMDevice device)
    {
        for (int i = 0; i < WaveOut.DeviceCount; i++)
        {
            var caps = WaveOut.GetCapabilities(i);
            if (caps.ProductName == device.FriendlyName)
                return i;
        }
        return 0;
    }

    void AudioLoop()
    {
        byte[] buffer = new byte[16384];

        while (running)
        {
            int read = audioStream.Read(buffer, 0, buffer.Length);
            if (read <= 0) break;

            waveProvider.AddSamples(buffer, 0, read);
        }
    }

    void VideoLoop()
    {
        while (running)
        {
            byte[] lenBytes = ReadExact(videoStream, 4);
            int len = BitConverter.ToInt32(lenBytes, 0);

            byte[] img = ReadExact(videoStream, len);

            using MemoryStream ms = new MemoryStream(img);
            Image frame = Image.FromStream(ms);

            BeginInvoke(() =>
            {
                var old = box.Image;
                box.Image = frame;
                old?.Dispose();
            });
        }
    }

    byte[] ReadExact(NetworkStream s, int size)
    {
        byte[] buffer = new byte[size];
        int offset = 0;

        while (offset < size)
        {
            int read = s.Read(buffer, offset, size - offset);
            if (read <= 0) throw new Exception("Disconnected");
            offset += read;
        }

        return buffer;
    }

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.Run(new ViewerForm());
    }
}