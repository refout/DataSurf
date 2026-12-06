# 注释与 region 规范

注释按 Microsoft Learn 的《Common C# code conventions》与 C# 语言规范执行；`#region` 只是折叠指令，不承担分区语义。本文件说明 DataSurf 里什么该写注释、什么该用 region、什么该删。

## 1. 单行注释

适用于解释“为什么这样做”“这里有什么坑”“这段逻辑对应哪个外部行为”，不适用于复述代码表面动作。

- 用 `//`，不用 `/* */` 写长段说明；成篇的背景放 `docs/`。
- 注释独占一行，不跟在代码尾部。
- `//` 与正文之间留一个空格；中文正文直接写，英文首字母大写。
- 一句话写完就加句号；不要写“如下”“以上”这种依赖上下文的指代。

反例：

```csharp
var sql = BuildSql(); // 构建 SQL
```

正例：

```csharp
// SQL Server 的 SHOWPLAN_ALL 会附带执行统计，必须在同一会话里关掉，
// 否则后续语句会继续返回计划而不是结果集。
```

## 2. XML 文档注释

类型、公开成员、需要被 IntelliSense 展示的成员用 `///`，至少写 `<summary>`；有参数写 `<param>`，有返回值写 `<returns>`，泛型写 `<typeparam>`。

- 文档正文用完整句子，句末加句号。
- 公共 API 默认都要有 `<summary>`；私有成员只在行为不直观时补，避免把内部实现细节写成对外承诺。
- 部分类（`partial`）的文档注释会合并到同一个类型条目；只在主声明上写类型级说明，分部文件不重复。
- 不在注释里写会过期的实现细节，例如具体行号、临时开关名。

```csharp
/// <summary>
/// 按当前方言把查询包装成带行数上限的分页语句。
/// </summary>
/// <param name="sql">原始查询，末尾分号可有可无。</param>
/// <param name="limit">最多返回的行数。</param>
/// <returns>可直接执行的 SQL。</returns>
string Page(string sql, int limit, int offset);
```

## 3. region

`#region` 在 C# 里没有语义，只是让编辑器折叠。它适合长文件里稳定、互不交叉的成员组，不适合替代注释，也不适合包住单个方法。

使用条件（同时满足才用）：

1. 文件超过 300 行，且确实有 3 组以上成员；
2. 每组有明确的职责名，能对应到一个 partial 文件名或一个外部动作集合；
3. 分组边界短期内不会频繁移动。

写法：

```csharp
#region 执行计划

/// <summary>...</summary>
private async Task ExplainAnalyzeRawAsync()
{
}

#endregion
```

限制：

- region 名用职责短语，不写“其他”“杂项”“工具方法”这类无信息量的词。
- 不嵌套 region；需要二级分组时，说明该拆文件了。
- 不用 region 包字段、构造函数、单个属性或单个方法。
- 职责已经由 partial 文件名表达（例如 `ShellWindow.Results.cs`）时，文件内部不再加同名 region。
- 一个文件里 region 数量控制在 3–6 个；超过 6 个优先拆 partial。

## 4. 要清理的注释

- 装饰横幅：`// --- 执行变体 ---`、`// ===== 工具方法 =====`、整行星号框。要么升级为 `#region`，要么直接删。
- 复述代码的注释：`// 设置状态`、`// 返回结果`、`// 如果为空则返回`。
- 过期注释：行为已改但注释没改，直接删，不要留着“以防万一”。
- 被注释掉的代码块：删掉，历史在 git 里。
- 生成文件（`obj/`、`bin/`）里的注释不参与本规范。

## 5. 落地与检查

- 已把 `src/DataSurf.Desktop/Shell/ConsoleActions.cs` 的 6 条装饰横幅改成职责 region：控制台打开、历史与工作区提示、执行变体、执行计划、事务、自检回读。
- 新增或改动代码时按本文件执行；批量清理用 `Select-String -Pattern '^\s*//\s*-{3,}'` 先扫装饰横幅，再人工判断升级还是删除。
- `dotnet format` 不检查注释内容，注释质量靠评审和本文件的清单；提交前至少确认没有新增装饰横幅、没有注释掉的代码块、公开成员没有缺 `<summary>`。

## 参考

- Common C# code conventions：https://learn.microsoft.com/dotnet/csharp/fundamentals/coding-style/coding-conventions
- C# preprocessor directives（#region）：https://learn.microsoft.com/dotnet/csharp/language-reference/preprocessor-directives
- Recommended XML tags for C# documentation comments：https://learn.microsoft.com/dotnet/csharp/language-reference/xmldoc/recommended-tags
