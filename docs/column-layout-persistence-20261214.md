# 表数据页列布局持久化（#59）

DataGrip 2026.3 的表编辑器把每列状态塞进页签的 `FileEditorState`，关闭页签、重启 IDE 后原样回来。这不是"会话内记住"，是落 workspace 的持久化。本文记录字节码取证、判定，以及 DataSurf 对齐到哪一步。

## DataGrip 侧事实

`javap -p -classpath plugins/grid-plugin/lib/modules/intellij.grid.impl.jar com.intellij.database.editor.TableFileEditorState` 输出：

- 类实现 `com.intellij.openapi.fileEditor.FileEditorState`，字段 `columnOrderVersion`、`lastOpenedTimestamp`、`presentationMode`、`transposed`、`sessionName`、`filter`、`sorting`、`columnAttributes`、`projectRestartId`、`pageSize`、`extractorFactoryId`。
- 嵌套类 `TableFileEditorState$Column` 字段：`name`、`enabled`、`languageId`、`position`、`width`、`pinned`、`binaryDisplayType`、`numberDisplayType`。
- 常量 `UNKNOWN_COLUMN_POSITION`、`DEFAULT_OR_HIDDEN_COLUMN_POSITION`、`COMPLETE_COLUMN_ORDER`，配套静态方法 `toSerializedPosition(int)` / `fromSerializedPosition(int)`：位置按列名序列化，不按序号，列顺序变了也不会错位。
- `TableResultPanel` 里对应的运行态字段：`myColumnWidthState`、`myHiddenColumnSelectionHolder`、`myColumnsDisplayOrder`、`mySavedColumnsOrderPendingRestore`、`myVisibilityResetPending`；方法 `restorePinnedColumnsByName`、`savedColumnsOrder`、`restoreInitialPinnedColumns`、`restoreColumnWidths`、`captureColumnWidthForPersistence`、`rememberCurrentColumnWidths`、`rememberPinnedColumnNames`。

结论：可见性（`enabled`）、顺序（`position`）、宽度（`width`）、固定（`pinned`）、二进制/数字显示类型都在页签状态里，`projectRestartId` 与 `lastOpenedTimestamp` 参与合并，所以能跨重启。

## DataSurf 原状与改动

原状三处缺口：`TableColumnStates` 只是进程内 LRU，注解释义写着"不写进配置文件"；布局键只有 `schema.table`，两个连接里的同名表会串；`ResultGridView.Columns.cs` 挂着 `TODO(colmanage)` 说"是否落盘待实拍确认"。

改动：

- `src/DataSurf.Core/Results/GridParity/ColumnLayoutSnapshot.cs` 新增 `ColumnLayoutSnapshot` 与 `ColumnLayoutCodec`，隐藏列名、显示顺序、首列固定编码成一段字符串；列名按 URI 转义，标识符里带 `|`、引号、空格都不会把记录切错。
- `UiSettings` 新增 `TableColumnLayouts`（键 `连接名|schema.table`，值编码串），`ui.json` 里以 `tableColumnLayouts` 对象读写；空布局不写行。
- `TableColumnStates.Bind(UiSettings)` 在 `ShellWindow` 构造时接入；`Get` 内存未命中就回读 `ui.json` 并解码，`Save` 先写内存再写偏好文件，`Forget` 两边一起删。LRU 上限 256 不变。
- `TableDocument` 增加 `LayoutKey`，由 `ShellWindow.OpenTableDocumentAsync` 传 `连接名|schema.table`；`PersistColumnLayout` / `ApplyColumnLayout` 改走 `LayoutKey`。判断依据是 DataGrip 的 `TableFileEditorState$Column` 带 `name`，键必须能定位到"哪个连接里的哪张表"。
- `ResultGridView.Columns.cs` 的 `TODO(colmanage)` 换成上面两条事实：DataGrip 记在 `FileEditorState`；本类只做视图开关，表数据页由 `TableDocument` 落盘。

## 覆盖范围

已落盘：隐藏列集合、显示顺序、首列固定。

未落盘：列宽、显示类型。数据侧列宽现在每次打开按内容估算（`EstimateColumnWidth`），显示类型按列类型给默认值，两者都还没有按表记忆的入口。DataGrip 的 `width` / `binaryDisplayType` / `numberDisplayType` 属于同一个 `Column` 记录，补齐要等宽度与显示类型的按列存储先立起来，不在这条里硬塞。

## 验证

- `dotnet build DataSurf.slnx -c Debug`：0 警告 0 错误。
- `dotnet test tests/DataSurf.Core.Tests`：730 通过。新增 `ColumnLayoutCodecTests` 覆盖空布局、往返、带分隔符列名、坏串回落、`ui.json` 落盘回读。
- `dotnet test tests/DataSurf.Ui.Headless.Tests`：385 通过。

复算命令：

```powershell
& "C:\Users\hale\.jdks\jdk-1.8\bin\javap.exe" -p -classpath "C:\Users\hale\AppData\Local\Programs\DataGrip\plugins\grid-plugin\lib\modules\intellij.grid.impl.jar" com.intellij.database.editor.TableFileEditorState
```
