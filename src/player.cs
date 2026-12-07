using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows.Threading;

namespace TimerPlayer
{
    // ============ 播放内核（Windows 自带媒体组件，无第三方依赖）============
    static class Player
    {
        public static int PlayList(List<string> files, int durationSec, int volume, bool fullscreen)
        {
            int code = 0;
            if (files == null || files.Count == 0)
            {
                Util.Log("播放列表为空，退出");
                return 2;
            }
            if (volume < 0) volume = 0;
            if (volume > 100) volume = 100;

            System.Threading.Thread th = new System.Threading.Thread(delegate()
            {
                try
                {
                    if (Util.IsVideo(files[0])) RunVideo(files, durationSec, volume, fullscreen);
                    else RunAudio(files, durationSec, volume);
                }
                catch (Exception ex)
                {
                    Util.Log("播放异常: " + ex.Message);
                    code = 5;
                }
            });
            th.SetApartmentState(System.Threading.ApartmentState.STA);
            th.Start();
            th.Join();
            return code;
        }

        // 音频：一个播放器连续播完整张列表
        static void RunAudio(List<string> files, int durationSec, int volume)
        {
            Dispatcher disp = Dispatcher.CurrentDispatcher;
            System.Windows.Media.MediaPlayer mp = new System.Windows.Media.MediaPlayer();
            int idx = 0;
            bool done = false;
            Stopwatch sw = Stopwatch.StartNew();
            int hardLimit = durationSec > 0 ? durationSec : 3 * 3600;

            Action playNext = null;
            playNext = delegate()
            {
                if (idx >= files.Count) { done = true; return; }
                string f = files[idx++];
                Util.Log("播放(" + idx + "/" + files.Count + "): " + f);
                mp.Open(new Uri(f, UriKind.Absolute));
                mp.Play();
            };

            mp.MediaOpened += delegate(object s, EventArgs e) { mp.Volume = volume / 100.0; };
            mp.MediaEnded += delegate(object s, EventArgs e) { playNext(); };
            mp.MediaFailed += delegate(object s, System.Windows.Media.ExceptionEventArgs e)
            {
                Util.Log("播放失败，跳过: " + (e.ErrorException == null ? "未知错误" : e.ErrorException.Message));
                playNext();
            };

            DispatcherTimer timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromMilliseconds(200);
            timer.Tick += delegate(object s, EventArgs e)
            {
                if (done || sw.Elapsed.TotalSeconds >= hardLimit)
                {
                    timer.Stop();
                    try { mp.Stop(); } catch { }
                    try { mp.Close(); } catch { }
                    disp.InvokeShutdown();
                }
            };

            playNext();
            timer.Start();
            Dispatcher.Run();
            Util.Log("播放结束，共 " + idx + " 个文件，用时 " + Math.Round(sw.Elapsed.TotalSeconds) + " 秒");
        }

        // 视频：一个窗口里连续播，播完自动关
        static void RunVideo(List<string> files, int durationSec, int volume, bool fullscreen)
        {
            Dispatcher disp = Dispatcher.CurrentDispatcher;
            System.Windows.Window win = new System.Windows.Window();
            win.Title = "定时播放";
            win.WindowStyle = System.Windows.WindowStyle.None;
            win.ResizeMode = System.Windows.ResizeMode.NoResize;
            win.Background = System.Windows.Media.Brushes.Black;
            if (fullscreen)
            {
                win.WindowState = System.Windows.WindowState.Maximized;
                win.Topmost = true;
                win.ShowInTaskbar = false;
            }
            else
            {
                win.Width = 960;
                win.Height = 560;
                win.WindowStartupLocation = System.Windows.WindowStartupLocation.CenterScreen;
            }

            System.Windows.Controls.MediaElement me = new System.Windows.Controls.MediaElement();
            me.LoadedBehavior = System.Windows.Controls.MediaState.Manual;
            me.UnloadedBehavior = System.Windows.Controls.MediaState.Manual;
            me.Stretch = System.Windows.Media.Stretch.Uniform;
            me.Volume = volume / 100.0;
            win.Content = me;

            int idx = 0;
            bool closing = false;
            Action closeIt = delegate()
            {
                if (closing) return;
                closing = true;
                try { me.Stop(); } catch { }
                try { me.Close(); } catch { }
                try { win.Close(); } catch { }
                try { disp.InvokeShutdown(); } catch { }
            };
            Action playNext = null;
            playNext = delegate()
            {
                if (idx >= files.Count) { closeIt(); return; }
                string f = files[idx++];
                Util.Log("播放(" + idx + "/" + files.Count + "): " + f);
                me.Source = new Uri(f, UriKind.Absolute);
                me.Play();
            };

            me.MediaEnded += delegate(object s, System.Windows.RoutedEventArgs e) { playNext(); };
            me.MediaFailed += delegate(object s, System.Windows.ExceptionRoutedEventArgs e)
            {
                Util.Log("视频播放失败，跳过: " + (e.ErrorException == null ? "未知错误" : e.ErrorException.Message));
                playNext();
            };
            win.Loaded += delegate(object s, System.Windows.RoutedEventArgs e) { playNext(); };

            if (durationSec > 0)
            {
                DispatcherTimer timer = new DispatcherTimer();
                timer.Interval = TimeSpan.FromSeconds(durationSec);
                timer.Tick += delegate(object s, EventArgs e) { timer.Stop(); Util.Log("已到设定时长，停止播放"); closeIt(); };
                timer.Start();
            }

            win.Show();
            Dispatcher.Run();
            Util.Log("播放结束，共 " + idx + " 个文件");
        }
    }
}
