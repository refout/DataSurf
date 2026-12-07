// 桌面层按功能分成六个目录，命名空间跟随目录（IDE0130）。各目录之间互相引用很密，
// 逐文件补 using 只会制造噪音，这里统一放开；根命名空间只留 App 与入口，不被下层引用。
global using DataSurf.Desktop.Connections;
global using DataSurf.Desktop.Editors;
global using DataSurf.Desktop.Grid.View;
global using DataSurf.Desktop.Grid.Filtering;
global using DataSurf.Desktop.Grid.Editing;
global using DataSurf.Desktop.Grid.Export;
global using DataSurf.Desktop.Grid.Actions;
global using DataSurf.Desktop.Grid.Columns;
global using DataSurf.Desktop.Grid.SelfChecks;
global using DataSurf.Desktop.Schema.Tree;
global using DataSurf.Desktop.Schema.Editor.Table;
global using DataSurf.Desktop.Schema.Editor.Routine;
global using DataSurf.Desktop.Schema.Editor.Database;
global using DataSurf.Desktop.Schema.Editor.Panels;
global using DataSurf.Desktop.Schema.Ddl;
global using DataSurf.Desktop.Schema.Dependency;
global using DataSurf.Desktop.Schema.Sync;
global using DataSurf.Desktop.Schema.Diagram;
global using DataSurf.Desktop.Schema.Windows;
global using DataSurf.Desktop.Shell.Chrome;
global using DataSurf.Desktop.Shell.Editor;
global using DataSurf.Desktop.Shell.Documents;
global using DataSurf.Desktop.Shell.Settings;
global using DataSurf.Desktop.Shell.Windows;
global using DataSurf.Desktop.Shell.SelfChecks;
global using DataSurf.Desktop.Workspace;
