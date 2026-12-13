using GamerRadio.Model;
using GamerRadio.Services;
using System.IO;
using System.Net.Http;
using System.Windows.Media;
using System.Windows.Threading;

namespace GamerRadio.ViewModel.Pages
{
    public partial class DashboardViewModel : ObservableObject
    {
        private readonly MediaElementService _mediaElementService;

        private bool _isSeeking;
        private readonly DispatcherTimer _timer;

        [ObservableProperty]
        private bool _isPlaying;

        [ObservableProperty]
        private string _duration = "00:00";

        [ObservableProperty]
        private string _currentPoint = "00:00";

        [ObservableProperty]
        private double _progress;

        [ObservableProperty]
        private SongImage _currentlyPlaying = new();

        [ObservableProperty]
        private ImageSource? _wavRender;

        [ObservableProperty]
        private float _volume = 1.0f;
        partial void OnVolumeChanged(float value)
        {
            _mediaElementService.Volume = value;
        }

        public DashboardViewModel(MediaElementService mediaElementService)
        {
            _mediaElementService = mediaElementService;
            _mediaElementService.SongChange += HandleSongChange;
            _mediaElementService.PlayStatusChange += HandlePlayStatusChange;

            _timer = new()
            {
                Interval = TimeSpan.FromMilliseconds(20)
            };
            _timer.Tick += TimerTick;
            _timer.Start();
        }

        private void HandleSongChange(object? sender, EventArgs e)
        {
            if (sender is not SongImage song) return;
            CurrentlyPlaying = song;
        }
        private void HandlePlayStatusChange(object? sender, EventArgs e)
        {
            if (sender is bool isPlaying)
            {
                IsPlaying = isPlaying;
            }
        }

        public void StartSeeking()
        {
            _isSeeking = true;
        }

        public void StopSeeking(double sliderValue)
        {
            _isSeeking = false;
            if (_mediaElementService.MP3Reader != null)
            {
                _mediaElementService.MP3Reader.CurrentTime =
                    TimeSpan.FromSeconds(sliderValue / 100 * _mediaElementService.MP3Reader.TotalTime.TotalSeconds);
            }
        }

        private void TimerTick(object? sender, EventArgs e)
        {
            if (_mediaElementService.MP3Reader != null)
            {
                Duration = _mediaElementService.MP3Reader.TotalTime.ToString(@"mm\:ss") ?? "00:00";
                CurrentPoint = _mediaElementService.MP3Reader.CurrentTime.ToString(@"mm\:ss") ?? "00:00";

                if (_isSeeking) return;
                double total = _mediaElementService.MP3Reader.TotalTime.TotalSeconds;
                Progress = total > 0 ? 100 * _mediaElementService.MP3Reader.CurrentTime.TotalSeconds / total : 0;
            }
        }

        [RelayCommand]
        public void Pause() => _mediaElementService.Pause();
        [RelayCommand]
        public void PlayRandomSong() => _mediaElementService.PlayRandomSong();
        [RelayCommand]
        public void Previous() => _mediaElementService.Previous();

        private async Task<Stream> GetAudioStreamFromUriAsync(string uri)
        {
            using HttpClient client = new();
            var response = await client.GetAsync(uri);
            response.EnsureSuccessStatusCode();
            var audioData = await response.Content.ReadAsByteArrayAsync();
            return new MemoryStream(audioData);
        }
    }
}
