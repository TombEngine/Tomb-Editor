using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.TRX.Models;
using TombLib.Scripting.TRX.Resources;
using TombLib.Scripting.TRX.Services;

namespace TombLib.Scripting.TRX.Completion;

/// <summary>
/// Builds completion items from the GameFlow JSON schema.
/// </summary>
public sealed class TRXGameFlowCompletionService : ICompletionProvider, ICompletionTriggerCharacters
{
	private readonly ITRXGameFlowSchemaService _schemaService;
	private readonly ILogger _logger;

	/// <summary>
	/// Initializes a new instance of the <see cref="TRXGameFlowCompletionService"/> class.
	/// </summary>
	/// <param name="schemaService">The schema service used to source the GameFlow schema.</param>
	/// <param name="logger">The logger for failures, or <see langword="null"/> to log nothing.</param>
	public TRXGameFlowCompletionService(ITRXGameFlowSchemaService schemaService, ILogger? logger = null)
	{
		_schemaService = schemaService;
		_logger = logger ?? NullLogger.Instance;
	}

	/// <inheritdoc/>
	/// <remarks>The opening quote of a key opens the list, as it did in the old editor: the keys of a JSON5 file are mostly quoted.</remarks>
	public IReadOnlyList<char> TriggerCharacters { get; } = ['"'];

	/// <inheritdoc/>
	public Task<IReadOnlyList<CompletionItem>> GetCompletionItemsAsync(CompletionRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();
		return Task.FromResult(GetCompletionItems(request));
	}

	/// <inheritdoc/>
	public IReadOnlyList<CompletionItem> GetCompletionItems(CompletionRequest request)
	{
		ArgumentNullException.ThrowIfNull(request);

		// A quote that was just typed opens the list when it opens a string (an odd number of quotes before the caret), and not when it closes one, as in the old editor.
		if (request.Context.TriggerCharacter == '"' && !IsOpeningQuote(request))
			return [];

		try
		{
			var completionBuilder = new CompletionDataBuilder();

			// Schema-driven items are only available when the schema model loaded successfully;
			// JSON primitives are always valid completions regardless of schema availability.
			if (_schemaService.Model is { } model)
			{
				AddSchemaProperties(completionBuilder, model);
				AddSchemaConstants(completionBuilder, model);
			}

			AddJsonPrimitives(completionBuilder);

			// The provider returns the full contextually-valid candidate set; the session
			// coordinator owns word filtering so candidates are not filtered twice.
			return completionBuilder.Build();
		}
		catch (Exception exception)
		{
			_logger.LogWarning(exception, "Failed to build GameFlow completion items; returning an empty list.");
			return [];
		}
	}

	// The quotes of the line before the caret, which the escaped ones do not count in.
	private static bool IsOpeningQuote(CompletionRequest request)
	{
		string text = request.DocumentText;
		int caret = Math.Clamp(request.CaretOffset, 0, text.Length);
		int lineStart = caret == 0 ? 0 : text.LastIndexOf('\n', caret - 1) + 1;
		var quotes = 0;

		for (int i = lineStart; i < caret; i++)
		{
			if (text[i] == '\\')
				i++;
			else if (text[i] == '"')
				quotes++;
		}

		return quotes % 2 == 1;
	}

	private static void AddSchemaProperties(CompletionDataBuilder builder, TRXGameFlowSchemaModel model)
	{
		foreach (TRXGameFlowProperty property in model.Properties)
		{
			var text = $"\"{property.Name}\": ";
			var completionKind = property.IsArray ? CompletionItemKind.Array : CompletionItemKind.Property;
			var description = property.Description ?? $"Property: {property.Name}";

			builder.TryAdd(text, completionKind, description);
		}
	}

	private static void AddSchemaConstants(CompletionDataBuilder builder, TRXGameFlowSchemaModel model)
	{
		foreach (string constant in model.Keywords.Constants)
			builder.TryAdd($"\"{constant}\"", CompletionItemKind.Constant);
	}

	private static void AddJsonPrimitives(CompletionDataBuilder builder)
	{
		foreach (string primitive in Keywords.Values)
			builder.TryAdd(primitive, CompletionItemKind.Constant);
	}
}
