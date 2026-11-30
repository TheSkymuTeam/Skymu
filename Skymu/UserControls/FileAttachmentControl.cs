using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Skymu.AvaloniaTools;
using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Skymu.Controls
{
    public sealed class FileAttachmentControl : UserControl
    {
        public static readonly StyledProperty<Attachment[]> AttachmentsProperty =
            AvaloniaProperty.Register<FileAttachmentControl, Attachment[]>(nameof(Attachments));

        private readonly ItemsControl _items;

        public Attachment[] Attachments
        {
            get => GetValue(AttachmentsProperty);
            set => SetValue(AttachmentsProperty, value);
        }

        public FileAttachmentControl()
        {
            _items = new ItemsControl
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                ItemTemplate = new FuncDataTemplate<Attachment>((attachment, _) => BuildFileCard(attachment), false)
            };

            Content = _items;
            IsVisible = false;
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == AttachmentsProperty)
                UpdateAttachments();
        }

        private void UpdateAttachments()
        {
            Attachment[] files = (Attachments ?? Array.Empty<Attachment>())
                .Where(attachment => attachment != null
                    && attachment.Type != AttachmentType.Image
                    && attachment.Type != AttachmentType.ThumbnailImage)
                .ToArray();

            _items.ItemsSource = files;
            IsVisible = files.Length > 0;
        }

        private static Control BuildFileCard(Attachment attachment)
        {
            string fileName = ResolveFileName(attachment);
            long size = attachment.Size > 0 ? attachment.Size : (attachment.File?.Length ?? 0);

            var grid = new Grid { Width = 260 };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var name = new TextBlock
            {
                Text = fileName,
                Foreground = ResourceBrush("Text.VeryHighContrast", Brushes.Black),
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetRow(name, 0);
            Grid.SetColumn(name, 0);
            Grid.SetColumnSpan(name, 2);

            var button = new Button
            {
                Content = "Download",
                Foreground = ResourceBrush("Text.Hyperlink", Brushes.Blue),
                Background = Brushes.Transparent,
                BorderBrush = ResourceBrush("Text.LowContrast", Brushes.Gray),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(8, 2),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            Grid.SetRow(button, 0);
            Grid.SetColumn(button, 2);

            var sizeText = new TextBlock
            {
                Text = size > 0 ? "Size: " + FormatSize(size) : "Size: Unknown",
                Foreground = ResourceBrush("Text.LowContrast", Brushes.Gray),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 4, 8, 0)
            };
            Grid.SetRow(sizeText, 1);
            Grid.SetColumn(sizeText, 0);

            var progress = new ProgressBar
            {
                Maximum = 100,
                Minimum = 0,
                Value = 0,
                Height = 6,
                MinWidth = 80,
                IsVisible = false,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 0)
            };
            Grid.SetRow(progress, 1);
            Grid.SetColumn(progress, 1);
            Grid.SetColumnSpan(progress, 2);

            button.Click += async (_, _) => await DownloadAttachment(attachment, fileName, button, progress);

            grid.Children.Add(name);
            grid.Children.Add(button);
            grid.Children.Add(sizeText);
            grid.Children.Add(progress);

            return new Border
            {
                Width = 276,
                Background = ResourceBrush("Card.Background", Brushes.Transparent),
                BorderBrush = ResourceBrush("Text.LowContrast", Brushes.Gray),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(8, 6),
                Margin = new Thickness(0, 4, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = grid
            };
        }

        private static async Task DownloadAttachment(Attachment attachment, string fileName, Button button, ProgressBar progress)
        {
            if (attachment == null)
                return;

            string path = await GetSavePath(fileName);
            if (path == null)
                return;

            button.IsEnabled = false;
            button.Content = "Downloading...";
            progress.Value = 0;
            progress.IsIndeterminate = false;
            progress.IsVisible = true;

            try
            {
                if (attachment.File != null && attachment.File.Length > 0)
                    await WriteBytes(attachment.File, path, progress);
                else if (!string.IsNullOrWhiteSpace(attachment.Url))
                    await DownloadUrl(attachment.Url, path, progress);
                else
                    throw new InvalidOperationException("Attachment contains no downloadable data.");

                button.Content = "Downloaded";
            }
            catch (Exception ex)
            {
                progress.IsVisible = false;
                button.Content = "Retry";
                Universal.ExceptionHandler(ex);
            }
            finally
            {
                button.IsEnabled = true;
            }
        }

        private static async Task<string> GetSavePath(string fileName)
        {
            Window window = AvaloniaHelpers.GetMainWindow();
            if (window == null)
                return null;

            IStorageFile file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Download " + fileName,
                SuggestedFileName = fileName
            });

            return file?.TryGetLocalPath();
        }

        private static async Task WriteBytes(byte[] data, string path, ProgressBar progress)
        {
            using (var stream = File.Create(path))
            {
                const int chunkSize = 81920;
                for (int offset = 0; offset < data.Length; offset += chunkSize)
                {
                    int count = Math.Min(chunkSize, data.Length - offset);
                    await stream.WriteAsync(data, offset, count);
                    SetProgress(progress, offset + count, data.Length);
                }
                await stream.FlushAsync();
            }
            SetProgress(progress, data.Length, data.Length);
        }

        private static async Task DownloadUrl(string url, string path, ProgressBar progress)
        {
            using (HttpResponseMessage response = await Universal.SkymuHttpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                long total = response.Content.Headers.ContentLength ?? 0;
                Dispatcher.UIThread.Post(() => progress.IsIndeterminate = total <= 0);

                using (Stream source = await response.Content.ReadAsStreamAsync())
                using (var target = File.Create(path))
                {
                    var buffer = new byte[81920];
                    long downloaded = 0;
                    while (true)
                    {
                        int read = await source.ReadAsync(buffer, 0, buffer.Length);
                        if (read == 0)
                            break;
                        await target.WriteAsync(buffer, 0, read);
                        downloaded += read;
                        SetProgress(progress, downloaded, total);
                    }
                    await target.FlushAsync();
                    SetProgress(progress, downloaded, downloaded);
                }
            }
            Dispatcher.UIThread.Post(() => progress.IsIndeterminate = false);
        }

        private static void SetProgress(ProgressBar progress, long completed, long total)
        {
            double value = total > 0
                ? Math.Min(100, completed * 100.0 / total)
                : (completed > 0 ? 100 : 0);
            Dispatcher.UIThread.Post(() => progress.Value = value);
        }

        private static IBrush ResourceBrush(string key, IBrush fallback)
        {
            return Application.Current?.FindResource(key) as IBrush ?? fallback;
        }

        private static string ResolveFileName(Attachment attachment)
        {
            string name = attachment?.Name;
            if (string.IsNullOrWhiteSpace(name))
                return "download";

            name = Path.GetFileName(name.Replace('\\', '/'));
            foreach (char invalid in Path.GetInvalidFileNameChars())
                name = name.Replace(invalid, '_');

            return string.IsNullOrWhiteSpace(name) ? "download" : name;
        }

        private static string FormatSize(long bytes)
        {
            if (bytes < 1024)
                return bytes + " B";
            if (bytes < 1024 * 1024)
                return (bytes / 1024.0).ToString("0.0") + " KB";
            if (bytes < 1024 * 1024 * 1024)
                return (bytes / (1024.0 * 1024.0)).ToString("0.0") + " MB";
            return (bytes / (1024.0 * 1024.0 * 1024.0)).ToString("0.0") + " GB";
        }
    }
}
