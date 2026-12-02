namespace IntelligenceEngine.Core.Interfaces;

/// <summary>
/// A processing slice transforms an input value of type <typeparamref name="TIn"/>
/// into an output value of type <typeparamref name="TOut"/>.
/// Slices are the fundamental unit of work in the intelligence-engine pipeline.
/// </summary>
/// <typeparam name="TIn">Type of the input payload.</typeparam>
/// <typeparam name="TOut">Type of the output payload.</typeparam>
public interface ISlice<in TIn, TOut>
{
    /// <summary>Executes the slice logic.</summary>
    Task<TOut> ExecuteAsync(TIn input, CancellationToken cancellationToken = default);
}
