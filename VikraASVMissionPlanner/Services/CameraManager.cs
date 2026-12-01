using System;
using System.Drawing;
using System.Windows.Forms;
using OpenCvSharp;
using OpenCvSharp.Extensions;

namespace VikraASVMissionPlanner.Services
{
    /// <summary>
    /// Manages OpenCvSharp video capture lifecycle (webcam / RTSP feed),
    /// frame acquisition timer, and frame conversion.
    /// </summary>
    public sealed class CameraManager : IDisposable
    {
        private VideoCapture capture;
        private Timer frameTimer;
        private Mat currentMat;
        private int lastLoggedWidth = -1;
        private int lastLoggedHeight = -1;
        private bool isDisposed;

        public bool IsRunning => capture != null && capture.IsOpened();
        public bool IsRtspMode { get; private set; }
        public string CurrentSource { get; private set; }

        public event EventHandler<Bitmap> FrameAcquired;
        public event EventHandler<string> StatusChanged;
        public event EventHandler<string> ErrorOccurred;

        public CameraManager()
        {
            currentMat = new Mat();
        }

        public bool Start(string source)
        {
            Stop();

            CurrentSource = source;
            IsRtspMode = !int.TryParse(source, out int cameraIndex);

            try
            {
                if (IsRtspMode)
                {
                    capture = new VideoCapture(source, VideoCaptureAPIs.FFMPEG);
                }
                else
                {
                    capture = new VideoCapture(cameraIndex);
                }

                if (!capture.IsOpened())
                {
                    Stop();
                    ErrorOccurred?.Invoke(this, "Unable to open camera source: " + source);
                    StatusChanged?.Invoke(this, "Disconnected");
                    return false;
                }

                if (frameTimer == null)
                {
                    frameTimer = new Timer { Interval = 33 };
                    frameTimer.Tick += FrameTimer_Tick;
                }

                frameTimer.Start();
                StatusChanged?.Invoke(this, IsRtspMode ? "RTSP Active" : "Webcam Active");
                return true;
            }
            catch (Exception ex)
            {
                Stop();
                ErrorOccurred?.Invoke(this, "Camera initialization error: " + ex.Message);
                StatusChanged?.Invoke(this, "Disconnected");
                return false;
            }
        }

        public void Stop()
        {
            if (frameTimer != null)
            {
                frameTimer.Stop();
            }

            if (capture != null)
            {
                try
                {
                    capture.Release();
                    capture.Dispose();
                }
                catch { }
                finally
                {
                    capture = null;
                }
            }

            lastLoggedWidth = -1;
            lastLoggedHeight = -1;
            StatusChanged?.Invoke(this, "Disconnected");
        }

        private void FrameTimer_Tick(object sender, EventArgs e)
        {
            if (capture == null || !capture.IsOpened() || isDisposed)
                return;

            try
            {
                if (!capture.Read(currentMat) || currentMat.Empty())
                    return;

                if (currentMat.Width != lastLoggedWidth || currentMat.Height != lastLoggedHeight)
                {
                    lastLoggedWidth = currentMat.Width;
                    lastLoggedHeight = currentMat.Height;
                    System.Diagnostics.Debug.WriteLine($"[CAMERA_DIAGNOSTIC] Resolution: {lastLoggedWidth}x{lastLoggedHeight}");
                }

                using (Bitmap frame = BitmapConverter.ToBitmap(currentMat))
                {
                    FrameAcquired?.Invoke(this, frame);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[CAMERA_DIAGNOSTIC] Frame tick error: {ex.Message}");
            }
        }

        public void Dispose()
        {
            if (isDisposed)
                return;

            isDisposed = true;
            Stop();

            if (frameTimer != null)
            {
                frameTimer.Dispose();
                frameTimer = null;
            }

            if (currentMat != null)
            {
                currentMat.Dispose();
                currentMat = null;
            }
        }
    }
}
