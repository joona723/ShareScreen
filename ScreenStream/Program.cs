using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Windows.Forms;

class Program
{
    static NetworkStream videoStream;
    static NetworkStream audioStream;
    static Process ffmpeg;

    static void Main()
    {
        var videoServer = new TcpListener(IPAddress.Any, 5055);
        var audioServer = new TcpListener(IPAddress.Any, 5056);

        videoServer.Start();
        audioServer.Start();

        Console.WriteLine("Waiting video...");
        videoStream = videoServer.AcceptTcpClient().GetStream();

        Console.WriteLine("Waiting audio...");
        audioStream = audioServer.AcceptTcpClient().GetStream();

        StartAudioFFmpeg();

        while (true)
        {
            using Bitmap bmp = CaptureScreen(0);

            byte[] img = ImageToBytes(bmp);
            byte[] len = BitConverter.GetBytes(img.Length);

            videoStream.Write(len, 0, 4);
            videoStream.Write(img, 0, img.Length);

            Thread.Sleep(16);
        }
    }

    static void StartAudioFFmpeg()
    {
        ffmpeg = new Process();

        ffmpeg.StartInfo.FileName = "ffmpeg";
        ffmpeg.StartInfo.Arguments =
            "-f wasapi -i default " +
            "-ac 2 -ar 48000 " +
            "-f s16le -";   // 🔥 RAW PCM OUTPUT (IMPORTANT FIX)

        ffmpeg.StartInfo.RedirectStandardOutput = true;
        ffmpeg.StartInfo.UseShellExecute = false;
        ffmpeg.StartInfo.CreateNoWindow = true;

        ffmpeg.Start();

        new Thread(() =>
        {
            var buffer = new byte[8192];
            using var stream = ffmpeg.StandardOutput.BaseStream;

            while (true)
            {
                int read = stream.Read(buffer, 0, buffer.Length);
                if (read <= 0) break;

                audioStream.Write(buffer, 0, read);
            }
        })
        { IsBackground = true }.Start();
    }

    static Bitmap CaptureScreen(int index)
    {
        var screen = Screen.AllScreens[Math.Min(index, Screen.AllScreens.Length - 1)];
        Rectangle b = screen.Bounds;

        Bitmap bmp = new Bitmap(b.Width, b.Height);
        using (Graphics g = Graphics.FromImage(bmp))
            g.CopyFromScreen(b.Location, Point.Empty, b.Size);

        return bmp;
    }

    static byte[] ImageToBytes(Image img)
    {
        using MemoryStream ms = new MemoryStream();
        img.Save(ms, ImageFormat.Jpeg);
        return ms.ToArray();
    }
}