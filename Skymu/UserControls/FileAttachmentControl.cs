/*==========================================================*/
// Copyright © The Skymu Team and other contributors.
// For any inquiries or concerns, email contact@skymu.app.
/*==========================================================*/
// Modification or redistribution of this code is governed
// by the terms set out in the GNU GPL 2.0 or later.
/*==========================================================*/
// License: https://www.skymu.app/licenses/gpl-2.0
// SPDX-License-Identifier: GPL-2.0-or-later
/*==========================================================*/

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Skymu.Crossplatform;
using Skymu.Managers.Sounds;
using System;
using System.Diagnostics;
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

        public static Action<Attachment, string> DownloadCompleted;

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

            int textColumn = 0;
            int progressColumn = 1;
            int buttonColumn = 2;

            var icon = FileIconHelper.GetIcon(fileName);
            if (icon != null)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var iconImage = new Image
                {
                    Source = icon,
                    Width = 40,
                    Height = 40,
                    Margin = new Thickness(0, 0, 8, 0),
                    Stretch = Stretch.Uniform,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetRow(iconImage, 0);
                Grid.SetRowSpan(iconImage, 2);
                Grid.SetColumn(iconImage, 0);
                grid.Children.Add(iconImage);

                textColumn = 1;
                progressColumn = 2;
                buttonColumn = 3;
            }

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
            Grid.SetColumn(name, textColumn);
            Grid.SetColumnSpan(name, 2);

            string storedPath = attachment?.FilePath;
            string downloadPath = !string.IsNullOrWhiteSpace(storedPath) ? storedPath : GetDownloadPath(fileName);
            bool isDownloaded = attachment != null && attachment.IsDownloaded;
            bool hasLocalFile = isDownloaded && File.Exists(downloadPath);

            var button = new Button
            {
                Content = attachment?.IsUploading == true ? "Cancel" : (hasLocalFile ? "Open" : "Download"),
                Foreground = ResourceBrush("Text.VeryHighContrast", Brushes.Black),
                Background = Brushes.Transparent,
                BorderBrush = ResourceBrush("Text.LowContrast", Brushes.Gray),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(8, 2),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            Grid.SetRow(button, 0);
            Grid.SetColumn(button, buttonColumn);

            var sizeText = new TextBlock
            {
                Text = attachment?.IsUploading == true ? "Uploading " + FormatSize(size) : (size > 0 ? "Size: " + FormatSize(size) : "Size: Unknown"),
                Foreground = ResourceBrush("Text.LowContrast", Brushes.Gray),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 4, 8, 0)
            };
            Grid.SetRow(sizeText, 1);
            Grid.SetColumn(sizeText, textColumn);

            var progress = new ProgressBar
            {
                Maximum = 100,
                Minimum = 0,
                Value = attachment?.IsUploading == true ? attachment.UploadProgress : (hasLocalFile ? 100 : 0),
                Height = 6,
                MinWidth = 80,
                IsVisible = true,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 0)
            };
            Grid.SetRow(progress, 1);
            Grid.SetColumn(progress, progressColumn);
            Grid.SetColumnSpan(progress, 2);

            void UpdateUploadState()
            {
                bool uploading = attachment?.IsUploading == true;
                button.Content = uploading ? "Cancel" : (hasLocalFile ? "Open" : "Download");
                sizeText.Text = uploading
                    ? "Uploading " + FormatSize(size)
                    : (size > 0 ? "Size: " + FormatSize(size) : "Size: Unknown");
                progress.Value = uploading || attachment.UploadProgress >= 100
                    ? attachment.UploadProgress
                    : (hasLocalFile ? 100 : 0);
                progress.IsIndeterminate = false;
                progress.IsVisible = true;
            }

            UpdateUploadState();

            if (attachment != null)
            {
                attachment.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName == nameof(Attachment.IsUploading) || args.PropertyName == nameof(Attachment.UploadProgress))
                        Dispatcher.UIThread.Post(UpdateUploadState);
                };
            }

            button.Click += async (_, _) =>
            {
                if (attachment?.IsUploading == true)
                {
                    attachment.CancelUpload?.Invoke();
                    return;
                }
                await OnAttachmentAction(attachment, downloadPath, button, progress);
            };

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

        private static async Task OnAttachmentAction(Attachment attachment, string path, Button button, ProgressBar progress)
        {
            if (attachment == null)
                return;

            if (attachment.IsDownloaded && File.Exists(path))
            {
                try
                {
                    OpenFile(path);
                }
                catch (Exception ex)
                {
                    Universal.ExceptionHandler(ex);
                }
                return;
            }

            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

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

                attachment.IsDownloaded = true;
                attachment.FilePath = path;
                SoundManager.Play("FT_COMPLETE");
                DownloadCompleted?.Invoke(attachment, path);
                button.Content = "Open";
            }
            catch (Exception ex)
            {
                progress.Value = 0;
                SoundManager.Play("FT_FAILED");
                button.Content = "Retry";
                Universal.ExceptionHandler(ex);
            }
            finally
            {
                button.IsEnabled = true;
            }
        }

        private static string GetDownloadPath(string fileName)
        {
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string downloads = Path.Combine(profile, "Downloads");
            Directory.CreateDirectory(downloads);

            string safeName = SanitizeFileName(fileName);
            string path = Path.Combine(downloads, safeName);
            if (!File.Exists(path))
                return path;

            string baseName = Path.GetFileNameWithoutExtension(safeName);
            string extension = Path.GetExtension(safeName);
            for (int i = 1; ; i++)
            {
                string candidate = Path.Combine(downloads, $"{baseName} ({i}){extension}");
                if (!File.Exists(candidate))
                    return candidate;
            }
        }

        private static void OpenFile(string path)
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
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
            return SanitizeFileName(attachment?.Name);
        }

        private static string SanitizeFileName(string name)
        {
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
