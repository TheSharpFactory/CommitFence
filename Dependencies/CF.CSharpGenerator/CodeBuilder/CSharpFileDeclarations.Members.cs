#region Usings
using System;
#endregion

namespace CF.CodeGeneration;

/// <summary>
/// Fields, properties, methods and constructors from their declarations.
/// </summary>
public static partial class CSharpFileDeclarations
{
    extension(CSharpFile)
    {
        #region Fields
        /// <summary>
        /// Writes a field: its documentation comment, its modifiers, type and name, and its default value when it has one.
        /// </summary>
        /// <param name="field">The field to write.</param>
        public static void Field(FieldDeclaration field)
        {
            CSharpFile.FieldXmlComment(field);
            MemberSignature(field, field.IsReadonly);

            if(!string.IsNullOrWhiteSpace(field.DefaultValue))
            {
                CSharpFile.Append(" = ");
                CSharpFile.Append(field.DefaultValue);
            }

            CSharpFile.Append(';');
            CSharpFile.EmptyLine();
        }
        #endregion

        #region Properties
        /// <summary>
        /// Writes a property on one line: its documentation comment, its attributes, its modifiers, type and name, its
        /// accessors by its kind, and its default value when it has one.
        /// </summary>
        /// <param name="prop">The property to write.</param>
        public static void Property(PropertyDeclaration prop)
        {
            CSharpFile.PropXmlComment(prop);

            if(prop.Attributes != null && prop.Attributes.Count > 0)
            {
                foreach(var attribute in prop.Attributes)
                {
                    CSharpFile.Attribute(attribute);
                }
            }

            MemberSignature(prop);
            CSharpFile.Append(" {");

            switch(prop.Kind)
            {
                case PropertyKind.Auto:
                    CSharpFile.Append(" get; ");
                    AppendSetterModifier(prop);
                    CSharpFile.Append("set;");
                    break;
                case PropertyKind.AutoNoSetter:
                    CSharpFile.Append(" get;");
                    break;
                case PropertyKind.Full:
                case PropertyKind.FullNoSetter:
                    ComposeBackingFieldName(prop);
                    CSharpFile.Append(" get{ return ");
                    CSharpFile.Append(prop.BackingField);
                    CSharpFile.Append("; }");

                    if(prop.Kind == PropertyKind.FullNoSetter)
                        break;

                    CSharpFile.Append(' ');
                    AppendSetterModifier(prop);
                    CSharpFile.Append("set{ ");
                    CSharpFile.Append(prop.BackingField);
                    CSharpFile.Append(" = value; }");
                    break;
                default:
                    throw new ArgumentException($"Property kind '{prop.Kind}' is not supported.");
            }

            CSharpFile.Append(" }");

            if(!string.IsNullOrWhiteSpace(prop.DefaultValue))
            {
                CSharpFile.Append(" = ");
                CSharpFile.Append(prop.DefaultValue);
                CSharpFile.Append(';');
            }

            CSharpFile.EmptyLine();
        }

        /// <summary>
        /// Opens a property whose accessors are written one by one: its documentation comment, its modifiers, type and
        /// name, and '{'. Close it with CloseProperty.
        /// </summary>
        /// <param name="prop">The property to open.</param>
        public static void OpenProperty(PropertyDeclaration prop)
        {
            CSharpFile.PropXmlComment(prop);
            MemberSignature(prop);
            CSharpFile.EmptyLine();
            CSharpFile.OpenBlock();
        }

        /// <summary>
        /// Closes a property opened with OpenProperty.
        /// </summary>
        public static void CloseProperty()
        {
            CSharpFile.CloseBlock();
        }

        /// <summary>
        /// Opens the getter of a property: 'get' and '{'. Close it with CloseGetter.
        /// </summary>
        public static void OpenGetter()
        {
            CSharpFile.LineNoEnding("get");
            CSharpFile.OpenBlock();
        }

        /// <summary>
        /// Closes a getter opened with OpenGetter.
        /// </summary>
        public static void CloseGetter()
        {
            CSharpFile.CloseBlock();
        }

        /// <summary>
        /// Opens the setter of a property: 'set' and '{'. Close it with CloseSetter.
        /// </summary>
        public static void OpenSetter()
        {
            CSharpFile.LineNoEnding("set");
            CSharpFile.OpenBlock();
        }

        /// <summary>
        /// Closes a setter opened with OpenSetter.
        /// </summary>
        public static void CloseSetter()
        {
            CSharpFile.CloseBlock();
        }
        #endregion

        #region Methods
        /// <summary>
        /// Writes the declaration of a method: its documentation comment, attributes, modifiers, return type, name,
        /// type parameters, parameters with their defaults and constraints. It ends with ';' for an interface member,
        /// an abstract method or a partial method; the body is not written.
        /// </summary>
        /// <param name="method">The method to declare.</param>
        public static void DeclareMethod(MethodDeclaration method)
        {
            CSharpFile.MethodXmlComment(method);

            if(method.Attributes != null && method.Attributes.Count > 0)
            {
                foreach(var attribute in method.Attributes)
                {
                    CSharpFile.Attribute(attribute);
                }
            }

            MemberSignature(method);
            ComposeGenericParams(method);
            CSharpFile.Append('(');
            ComposeParameters(method.Parameters, true);
            CSharpFile.Append(')');
            ComposeGenericConstraints(method);

            if(method.IsInterfaceMember || method.InheritanceModifier == InheritanceModifiers.Abstract || method.IsPartial)
                CSharpFile.Append(';');

            CSharpFile.EmptyLine();
        }
        #endregion

        #region Constructors
        /// <summary>
        /// Writes the declaration of a constructor: its documentation comment, its access modifier (static for a static
        /// constructor), its name, its parameters and the constructor it calls. The body is not written.
        /// </summary>
        /// <param name="constructor">The constructor to declare.</param>
        public static void Constructor(ConstructorDeclaration constructor)
        {
            CSharpFile.ConstructorXmlComment(constructor);

            //a static constructor takes no access modifier
            CSharpFile.AppendIndented(constructor.IsStatic ? "static" : _accessModifiers[constructor.AccessModifier]);
            CSharpFile.Append(' ');
            CSharpFile.Append(constructor.Name);
            CSharpFile.Append('(');
            ComposeParameters(constructor.Parameters, false);
            CSharpFile.Append(')');

            if(!string.IsNullOrWhiteSpace(constructor.BaseConstructor))
            {
                CSharpFile.Append(" : ");
                CSharpFile.Append(constructor.BaseConstructor);
            }

            CSharpFile.EmptyLine();
        }

        /// <summary>
        /// Writes a constructor with an empty body: its declaration, then '{' and '}'.
        /// </summary>
        /// <param name="member">The constructor to write.</param>
        public static void ConstructorEmpty(ConstructorDeclaration member)
        {
            CSharpFile.Constructor(member);
            CSharpFile.OpenBlock();
            CSharpFile.CloseBlock();
        }
        #endregion
    }

    private static void AppendSetterModifier(PropertyDeclaration prop)
    {
        if(prop.SetterModifier == AccessModifiers.None)
            return;

        CSharpFile.Append(_accessModifiers[prop.SetterModifier]);
        CSharpFile.Append(' ');
    }

    private static void ComposeBackingFieldName(PropertyDeclaration prop)
    {
        if(!string.IsNullOrWhiteSpace(prop.BackingField))
            return;

        var name = prop.Name;

        prop.BackingField = "_" + name[0].ToString().ToLowerInvariant() + name.AsSpan(1).ToString();
    }
}