using GagambaDex.Models;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SkiaSharp;

namespace GagambaDex.Services;

/// <summary>
/// Uses the packaged ONNX classifier and labels for offline insect identification.
/// </summary>
public sealed class InsectClassifierService
{
	private const string ModelFileName = "insect_classifier.onnx";
	private const string LabelsFileName = "species_labels.txt";
	private const int ImageSize = 224;
	private static readonly float[] Mean = [0.485f, 0.456f, 0.406f];
	private static readonly float[] StandardDeviation = [0.229f, 0.224f, 0.225f];

	private readonly DatabaseService _databaseService;
	private readonly SemaphoreSlim _loadLock = new(1, 1);
	private InferenceSession? _session;
	private string? _inputName;
	private string? _outputName;
	private string[]? _labels;

	public InsectClassifierService(DatabaseService databaseService)
	{
		_databaseService = databaseService;
	}

	public async Task<IReadOnlyList<PredictionResult>> ClassifyAsync(
		Stream imageStream,
		int resultCount = 3,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(imageStream);
		if (resultCount <= 0)
		{
			throw new ArgumentOutOfRangeException(nameof(resultCount));
		}

		await EnsureLoadedAsync(cancellationToken);
		return await Task.Run(
			() => ClassifyCore(imageStream, resultCount, cancellationToken),
			cancellationToken);
	}

	private async Task EnsureLoadedAsync(CancellationToken cancellationToken)
	{
		if (_session is not null)
		{
			return;
		}

		await _loadLock.WaitAsync(cancellationToken);
		try
		{
			if (_session is not null)
			{
				return;
			}

			try
			{
				var modelBytes = await ReadPackageBytesAsync(ModelFileName, cancellationToken);
				_session = new InferenceSession(modelBytes);

				var input = _session.InputMetadata.FirstOrDefault();
				var output = _session.OutputMetadata.FirstOrDefault();
				if (input.Key is null || output.Key is null)
				{
					throw new InvalidDataException("The ONNX model does not expose an input and output tensor.");
				}

				_inputName = input.Key;
				_outputName = output.Key;
				ValidateInputShape(input.Value.Dimensions);

				var labelsText = await ReadPackageTextAsync(LabelsFileName, cancellationToken);
				_labels = labelsText
					.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
				if (_labels.Length == 0 || _labels.Distinct(StringComparer.Ordinal).Count() != _labels.Length)
				{
					throw new InvalidDataException("species_labels.txt must contain unique species labels.");
				}

				ValidateOutputShape(output.Value.Dimensions, _labels.Length);
			}
			catch (Exception exception) when (exception is FileNotFoundException
				or DirectoryNotFoundException
				or InvalidDataException
				or OnnxRuntimeException)
			{
				_session?.Dispose();
				_session = null;
				throw new ClassifierException(
					"The offline classifier assets are missing or invalid. Train the model to generate insect_classifier.onnx and species_labels.txt in Resources/Raw.",
					exception);
			}
		}
		finally
		{
			_loadLock.Release();
		}
	}

	private IReadOnlyList<PredictionResult> ClassifyCore(
		Stream imageStream,
		int resultCount,
		CancellationToken cancellationToken)
	{
		try
		{
			using var source = SKBitmap.Decode(imageStream);
			if (source is null || source.Width == 0 || source.Height == 0)
			{
				throw new InvalidDataException("The selected file is not a valid image.");
			}

			var tensor = CreateImageTensor(source);
			var inputs = new[] { NamedOnnxValue.CreateFromTensor(_inputName!, tensor) };
			using var results = _session!.Run(inputs);
			var output = results.FirstOrDefault(result => result.Name == _outputName)
				?? results.First();
			var scores = output.AsEnumerable<float>().ToArray();
			if (scores.Length != _labels!.Length || scores.Any(score => !float.IsFinite(score)))
			{
				throw new InvalidDataException("The model output does not match its species label list.");
			}

			var maxScore = scores.Max();
			var probabilities = new double[scores.Length];
			var sum = 0d;
			for (var index = 0; index < scores.Length; index++)
			{
				cancellationToken.ThrowIfCancellationRequested();
				probabilities[index] = Math.Exp(scores[index] - maxScore);
				sum += probabilities[index];
			}

			var selected = Enumerable.Range(0, scores.Length)
				.OrderByDescending(index => probabilities[index])
				.Take(resultCount)
				.ToArray();

			var predictions = new List<PredictionResult>(selected.Length);
			foreach (var index in selected)
			{
				cancellationToken.ThrowIfCancellationRequested();
				var species = _databaseService.GetSpeciesByLabelAsync(_labels[index]).GetAwaiter().GetResult();
				predictions.Add(new PredictionResult
				{
					Label = _labels[index],
					ScientificName = species?.ScientificName ?? _labels[index],
					CommonName = species?.CommonName,
					Order = species?.Order,
					Family = species?.Family,
					Confidence = sum == 0 ? 0 : probabilities[index] / sum
				});
			}

			return predictions;
		}
		catch (ClassifierException)
		{
			throw;
		}
		catch (Exception exception) when (exception is InvalidDataException or OnnxRuntimeException)
		{
			throw new ClassifierException("The selected image could not be classified.", exception);
		}
	}

	private static DenseTensor<float> CreateImageTensor(SKBitmap source)
	{
		var cropSize = Math.Min(source.Width, source.Height);
		var cropLeft = (source.Width - cropSize) / 2;
		var cropTop = (source.Height - cropSize) / 2;
		var sourceRect = new SKRect(cropLeft, cropTop, cropLeft + cropSize, cropTop + cropSize);
		var destination = new SKBitmap(new SKImageInfo(ImageSize, ImageSize, SKColorType.Rgba8888, SKAlphaType.Premul));
		using (var canvas = new SKCanvas(destination))
		{
			canvas.Clear(SKColors.Black);
			canvas.DrawBitmap(source, sourceRect, new SKRect(0, 0, ImageSize, ImageSize), new SKPaint { FilterQuality = SKFilterQuality.High });
		}

		var tensor = new DenseTensor<float>([1, 3, ImageSize, ImageSize]);
		for (var y = 0; y < ImageSize; y++)
		{
			for (var x = 0; x < ImageSize; x++)
			{
				var color = destination.GetPixel(x, y);
				tensor[0, 0, y, x] = (color.Red / 255f - Mean[0]) / StandardDeviation[0];
				tensor[0, 1, y, x] = (color.Green / 255f - Mean[1]) / StandardDeviation[1];
				tensor[0, 2, y, x] = (color.Blue / 255f - Mean[2]) / StandardDeviation[2];
			}
		}

		destination.Dispose();
		return tensor;
	}

	private static void ValidateInputShape(IReadOnlyList<int> dimensions)
	{
		if (dimensions.Count != 4
			|| dimensions[0] != 1
			|| dimensions[1] != 3
			|| dimensions[2] != ImageSize
			|| dimensions[3] != ImageSize)
		{
			throw new InvalidDataException("The ONNX model input must have shape [1, 3, 224, 224].");
		}
	}

	private static void ValidateOutputShape(IReadOnlyList<int> dimensions, int labelCount)
	{
		if (dimensions.Count != 2 || dimensions[^1] != labelCount)
		{
			throw new InvalidDataException("The model output count does not match species_labels.txt.");
		}
	}

	private static async Task<byte[]> ReadPackageBytesAsync(string fileName, CancellationToken cancellationToken)
	{
		await using var stream = await FileSystem.OpenAppPackageFileAsync(fileName);
		using var memory = new MemoryStream();
		await stream.CopyToAsync(memory, cancellationToken);
		return memory.ToArray();
	}

	private static async Task<string> ReadPackageTextAsync(string fileName, CancellationToken cancellationToken)
	{
		await using var stream = await FileSystem.OpenAppPackageFileAsync(fileName);
		using var reader = new StreamReader(stream);
		return await reader.ReadToEndAsync(cancellationToken);
	}
}

public sealed class ClassifierException : Exception
{
	public ClassifierException(string message, Exception innerException)
		: base(message, innerException)
	{
	}
}
