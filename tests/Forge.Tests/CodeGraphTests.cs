using Forge.Core.Rules;

namespace Forge.Tests;

public class ImportParserTests
{
    [Fact]
    public void Parse_TypeScript_ReturnsImportsRequiresAndReexports()
    {
        var code = """
            import { a } from './utils';
            import React from 'react';
            export * from "../shared/types";
            const x = require('./legacy');
            """;

        var imports = ImportParser.Parse(Languages.TypeScript, code);

        Assert.Equal(["./utils", "react", "../shared/types", "./legacy"], imports);
    }

    [Fact]
    public void Parse_Python_HandlesRelativeAbsoluteAndBareDotImports()
    {
        var code = """
            from .models import Book
            from app.services import loans
            from . import config, helpers
            import os, app.db
            """;

        var imports = ImportParser.Parse(Languages.Python, code);

        Assert.Contains(".models", imports);
        Assert.Contains("app.services", imports);
        Assert.Contains(".config", imports);
        Assert.Contains(".helpers", imports);
        Assert.Contains("app.db", imports);
    }

    [Fact]
    public void Parse_CSharp_IgnoresStaticAndAliasUsings()
    {
        var code = """
            using System.Text;
            using static System.Math;
            using Json = System.Text.Json.JsonSerializer;
            using Forge.Core.Rules;
            """;

        Assert.Equal(["System.Text", "Forge.Core.Rules"], ImportParser.Parse(Languages.CSharp, code));
    }

    [Fact]
    public void ParseDeclaration_ReadsJavaPackageAndCSharpNamespace()
    {
        Assert.Equal("com.uni.db", ImportParser.ParseDeclaration(Languages.Java, "package com.uni.db;\nclass A {}"));
        Assert.Equal("Forge.Core", ImportParser.ParseDeclaration(Languages.CSharp, "namespace Forge.Core;\n"));
    }
}

public class CodeGraphBuilderTests
{
    [Fact]
    public void Build_ResolvesRelativeTypeScriptImports_AndIgnoresPackages()
    {
        var files = new List<SourceFile>
        {
            new("src/app.ts", Languages.TypeScript, "import { api } from './api';\nimport x from 'lodash';"),
            new("src/api/index.ts", Languages.TypeScript, "import { cfg } from '../config';"),
            new("src/config.ts", Languages.TypeScript, "export const cfg = 1;"),
        };

        var graph = CodeGraphBuilder.Build(files);

        Assert.Contains(new GraphEdge("src/app.ts", "src/api/index.ts"), graph.Edges);
        Assert.Contains(new GraphEdge("src/api/index.ts", "src/config.ts"), graph.Edges);
        Assert.Equal(2, graph.Edges.Count);
    }

    [Fact]
    public void Build_ResolvesJavaImportsByPackage_AndComputesFanInFanOut()
    {
        var files = new List<SourceFile>
        {
            new("src/a/Main.java", Languages.Java, "package com.x;\nimport com.x.db.Database;\nimport com.x.model.*;"),
            new("src/a/db/Database.java", Languages.Java, "package com.x.db;"),
            new("src/a/model/Book.java", Languages.Java, "package com.x.model;\nimport com.x.db.Database;"),
            new("src/a/model/Member.java", Languages.Java, "package com.x.model;"),
        };

        var graph = CodeGraphBuilder.Build(files);
        var database = graph.Nodes.Single(n => n.Path == "src/a/db/Database.java");
        var main = graph.Nodes.Single(n => n.Path == "src/a/Main.java");

        Assert.Equal(2, database.FanIn);  // Main and Book import it
        Assert.Equal(3, main.FanOut);     // Database + Book + Member (wildcard)
        Assert.Equal("src/a/db/Database.java", graph.MostCentral(1).Single().Path);
    }

    [Fact]
    public void Build_ResolvesPythonRelativeAndAbsoluteImports()
    {
        var files = new List<SourceFile>
        {
            new("app/main.py", Languages.Python, "from .services import loans\nfrom app.models import Book"),
            new("app/services/__init__.py", Languages.Python, ""),
            new("app/models.py", Languages.Python, ""),
        };

        var graph = CodeGraphBuilder.Build(files);

        Assert.Contains(new GraphEdge("app/main.py", "app/services/__init__.py"), graph.Edges);
        Assert.Contains(new GraphEdge("app/main.py", "app/models.py"), graph.Edges);
    }

    [Fact]
    public void Build_NeverCreatesSelfEdges()
    {
        var files = new List<SourceFile>
        {
            new("A.cs", Languages.CSharp, "namespace App;\nusing App;"),
            new("B.cs", Languages.CSharp, "namespace App;"),
        };

        var graph = CodeGraphBuilder.Build(files);

        Assert.DoesNotContain(graph.Edges, e => e.From == e.To);
        Assert.Contains(new GraphEdge("A.cs", "B.cs"), graph.Edges);
    }
}
