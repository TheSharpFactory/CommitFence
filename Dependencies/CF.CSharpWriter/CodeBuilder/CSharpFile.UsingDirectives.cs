namespace CF.CodeGeneration;

/// <summary>
/// The using directives at the top of a file.
/// </summary>
public static partial class CSharpFile
{
    /// <summary>
    /// <c>using name;</c>
    /// </summary>
    /// <param name="name">The namespace that is used.</param>
    public static void UsingNamespace(string name)
    {
        AppendIndent().Append("using ").Append(name);
        EndStatement(name);
    }

    /// <summary>
    /// <c>using static type;</c>
    /// </summary>
    /// <param name="type">The type whose static members are used.</param>
    public static void UsingStatic(string type)
    {
        AppendIndent().Append("using static ").Append(type);
        EndStatement(type);
    }

    /// <summary>
    /// <c>using alias = target;</c>
    /// </summary>
    /// <param name="alias">The alias that is declared.</param>
    /// <param name="target">The namespace or type the alias stands for.</param>
    public static void UsingAlias(string alias, string target)
    {
        AppendIndent().Append("using ").Append(alias).Append(" = ").Append(target);
        EndStatement(target);
    }

    /// <summary>
    /// <c>global using name;</c>
    /// </summary>
    /// <param name="name">The namespace that is used in every file of the compilation.</param>
    public static void GlobalUsing(string name)
    {
        AppendIndent().Append("global using ").Append(name);
        EndStatement(name);
    }
}