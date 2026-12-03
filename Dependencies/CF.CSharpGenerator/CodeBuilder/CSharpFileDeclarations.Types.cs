namespace CF.CodeGeneration;

/// <summary>
/// Classes, interfaces and enums from their declarations.
/// </summary>
public static partial class CSharpFileDeclarations
{
    extension(CSharpFile)
    {
        #region Classes
        /// <summary>
        /// Opens a class: its summary, its attributes, its modifiers, name, type parameters, base class and interfaces,
        /// its constraints, and '{'. Close it with CloseClass.
        /// </summary>
        /// <param name="declaration">The class to open.</param>
        public static void OpenClass(ClassDeclaration declaration)
        {
            XmlSummaryLines(declaration.Summary);

            if(declaration.Attributes != null && declaration.Attributes.Count > 0)
            {
                foreach(var attribute in declaration.Attributes)
                {
                    CSharpFile.Attribute(attribute);
                }
            }

            CSharpFile.AppendIndented(_accessModifiers[declaration.AccessModifier]);

            if(declaration.IsStatic)
                CSharpFile.Append(" static");

            if(declaration.InheritanceModifier != InheritanceModifiers.None)
            {
                CSharpFile.Append(' ');
                CSharpFile.Append(_inheritanceModifiers[declaration.InheritanceModifier]);
            }

            if(declaration.IsPartial)
                CSharpFile.Append(" partial");

            CSharpFile.Append(" class ");
            CSharpFile.Append(declaration.Name);
            ComposeGenericParams(declaration);

            if(declaration.IsDerived || declaration.ImplementsInterfaces)
            {
                CSharpFile.Append(" : ");

                var separator = "";

                if(declaration.IsDerived)
                {
                    CSharpFile.Append(declaration.BaseClass);
                    separator = ", ";
                }

                if(declaration.ImplementsInterfaces)
                {
                    foreach(var i in declaration.Interfaces)
                    {
                        CSharpFile.Append(separator);
                        CSharpFile.Append(i);
                        separator = ", ";
                    }
                }
            }

            ComposeGenericConstraints(declaration);
            CSharpFile.EmptyLine();
            CSharpFile.OpenBlock();
        }

        /// <summary>
        /// Writes the file-scoped namespace of a class, then opens the class.
        /// </summary>
        /// <param name="declaration">The class to open; its Namespace names the namespace.</param>
        public static void OpenClassWithNamespace(ClassDeclaration declaration)
        {
            CSharpFile.OpenNamespace(declaration.Namespace);
            CSharpFile.OpenClass(declaration);
        }

        /// <summary>
        /// Closes a class opened with OpenClass.
        /// </summary>
        public static void CloseClass()
        {
            CSharpFile.CloseBlock();
        }

        /// <summary>
        /// Closes a class opened with OpenClassWithNamespace. The file-scoped namespace has nothing to close.
        /// </summary>
        public static void CloseClassWithNamespace()
        {
            CSharpFile.CloseClass();
            CSharpFile.CloseNamespace();
        }
        #endregion

        #region Interfaces
        /// <summary>
        /// Opens an interface: its summary, its modifiers, name, type parameters and base interfaces, its constraints,
        /// and '{'. Close it with CloseInterface.
        /// </summary>
        /// <param name="declaration">The interface to open.</param>
        public static void OpenInterface(InterfaceDeclaration declaration)
        {
            XmlSummaryLines(declaration.Summary);
            CSharpFile.AppendIndented(_accessModifiers[declaration.AccessModifier]);

            if(declaration.IsPartial)
                CSharpFile.Append(" partial");

            CSharpFile.Append(" interface ");
            CSharpFile.Append(declaration.Name);
            ComposeGenericParams(declaration);

            if(declaration.ImplementsInterfaces)
            {
                CSharpFile.Append(" : ");

                var count = declaration.Interfaces.Count;

                for(var i = 0; i < count; i++)
                {
                    if(i > 0)
                        CSharpFile.Append(", ");

                    CSharpFile.Append(declaration.Interfaces[i]);
                }
            }

            ComposeGenericConstraints(declaration);
            CSharpFile.EmptyLine();
            CSharpFile.OpenBlock();
        }

        /// <summary>
        /// Writes the file-scoped namespace of an interface, then opens the interface.
        /// </summary>
        /// <param name="declaration">The interface to open; its Namespace names the namespace.</param>
        public static void OpenInterfaceWithNamespace(InterfaceDeclaration declaration)
        {
            CSharpFile.OpenNamespace(declaration.Namespace);
            CSharpFile.OpenInterface(declaration);
        }

        /// <summary>
        /// Closes an interface opened with OpenInterface.
        /// </summary>
        public static void CloseInterface()
        {
            CSharpFile.CloseBlock();
        }

        /// <summary>
        /// Closes an interface opened with OpenInterfaceWithNamespace. The file-scoped namespace has nothing to close.
        /// </summary>
        public static void CloseInterfaceWithNamespace()
        {
            CSharpFile.CloseInterface();
            CSharpFile.CloseNamespace();
        }
        #endregion

        #region Enums
        /// <summary>
        /// Opens an enum: its summary, its access modifier, name and underlying type, and '{'. Write its members with
        /// EnumMember and close it with CloseEnum.
        /// </summary>
        /// <param name="declaration">The enum to open.</param>
        public static void OpenEnum(EnumDeclaration declaration)
        {
            var underlyingType = (string)null;

            if(declaration.BaseType != null)
                underlyingType = declaration.BaseType.ToString();

            XmlSummaryLines(declaration.Summary);
            CSharpFile.OpenEnum(_accessModifiers[declaration.AccessModifier], declaration.Name, underlyingType);
        }

        /// <summary>
        /// Writes the file-scoped namespace of an enum, then opens the enum.
        /// </summary>
        /// <param name="declaration">The enum to open; its Namespace names the namespace.</param>
        public static void OpenEnumWithNamespace(EnumDeclaration declaration)
        {
            CSharpFile.OpenNamespace(declaration.Namespace);
            CSharpFile.OpenEnum(declaration);
        }

        /// <summary>
        /// Closes an enum opened with OpenEnum.
        /// </summary>
        public static void CloseEnum()
        {
            CSharpFile.CloseBlock();
        }

        /// <summary>
        /// Closes an enum opened with OpenEnumWithNamespace. The file-scoped namespace has nothing to close.
        /// </summary>
        public static void CloseEnumWithNamespace()
        {
            CSharpFile.CloseEnum();
            CSharpFile.CloseNamespace();
        }

        /// <summary>
        /// Writes a member of an enum: its summary, its name, and its value when it has one.
        /// </summary>
        /// <param name="member">The enum member to write.</param>
        public static void EnumMember(EnumMemberDeclaration member)
        {
            XmlSummaryLines(member.Summary);

            if(string.IsNullOrWhiteSpace(member.Value))
            {
                CSharpFile.EnumMember(member.Name);
            }
            else
            {
                CSharpFile.EnumMember(member.Name, member.Value);
            }
        }
        #endregion

        #region Namespaces
        /// <summary>
        /// Nothing to close: the namespace is file-scoped.
        /// </summary>
        public static void CloseNamespace()
        {
        }
        #endregion
    }
}