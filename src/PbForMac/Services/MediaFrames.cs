using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using PbForMac.Models;
using SkiaSharp;

namespace PbForMac.Services;

/// <summary>One reusable frame buffer; Skia handles blending and GIF/WebP disposal modes.</summary>
public sealed class MediaFrames : IDisposable
{
    public const int MaxFileBytes = 32 * 1024 * 1024;
    private readonly SKData _data;
    private readonly SKCodec _codec;
    private readonly SKCodecFrameInfo[] _frames;
    private readonly SKImageInfo _info;
    private int _previous = -1;
    public WriteableBitmap Bitmap { get; }
    public int FrameCount { get; }
    public int RepetitionCount => _codec.RepetitionCount;

    public static MediaAsset Import(string path)
    {
        if (new FileInfo(path).Length > MaxFileBytes)
            throw new InvalidDataException("Размер изображения должен быть не больше 32 МБ.");
        var asset = new MediaAsset { Name = Path.GetFileName(path), Data = Convert.ToBase64String(File.ReadAllBytes(path)) };
        using var check = new MediaFrames(asset);
        check.Decode(0);
        return asset;
    }

    public MediaFrames(MediaAsset asset)
    {
        if (asset.Data.Length > (MaxFileBytes + 2L) / 3 * 4)
            throw new InvalidDataException("Изображение слишком большое.");
        _data = SKData.CreateCopy(Convert.FromBase64String(asset.Data));
        try
        {
            _codec = SKCodec.Create(_data) ?? throw new InvalidDataException("Формат изображения не поддерживается или файл повреждён.");
            try
            {
                if (_codec.Info.Width <= 0 || _codec.Info.Height <= 0 || (long)_codec.Info.Width * _codec.Info.Height > 16_000_000)
                    throw new InvalidDataException("Изображение должно содержать не больше 16 миллионов пикселей.");
                _info = new SKImageInfo(_codec.Info.Width, _codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
                _frames = _codec.FrameInfo;
                FrameCount = Math.Max(1, _codec.FrameCount);
                Bitmap = new WriteableBitmap(new PixelSize(_info.Width, _info.Height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
            }
            catch { _codec.Dispose(); throw; }
        }
        catch { _data.Dispose(); throw; }
    }

    public TimeSpan Duration(int frame) => TimeSpan.FromMilliseconds(
        _frames.Length > frame && _frames[frame].Duration > 0 ? Math.Max(20, _frames[frame].Duration) : 100);

    public void Decode(int index)
    {
        if (index < 0 || index >= FrameCount) throw new ArgumentOutOfRangeException(nameof(index));
        var prior = _previous == index - 1 && _previous >= 0 && _frames.Length > _previous &&
            _frames[_previous].DisposalMethod != SKCodecAnimationDisposalMethod.RestorePrevious ? _previous : -1;
        using var pixels = Bitmap.Lock();
        var result = _codec.GetPixels(_info, pixels.Address, pixels.RowBytes, new SKCodecOptions(index, prior));
        if (result != SKCodecResult.Success)
            throw new InvalidDataException("Не удалось прочитать кадр изображения: " + result);
        _previous = index;
    }

    public void Dispose() { Bitmap.Dispose(); _codec.Dispose(); _data.Dispose(); }
}
