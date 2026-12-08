# DataGrip 数据源对话框：反编译取证记录（2026-12-08）

## 取证方式

craft-anything 0.6.1，Deep 模式；Java 运行时借用 DataGrip 自带 JBR 25.0.4.1。

```powershell
$env:PATH = 'C:\Users\xizxi\AppData\Local\Programs\DataGrip\jbr\bin;' + $env:PATH
$cli = 'C:\Users\xizxi\Apps\CraftAnything\craft-anything-0.6.1-windows-x64-portable\craft-anything-cli.exe'
$jar = 'C:\Users\xizxi\AppData\Local\Programs\DataGrip\plugins\DatabaseTools\lib\modules\intellij.database.impl.jar'

# 找类
& $cli --deep java-classes-find --path $jar --query 'ConfigEditor'

# 反编译（官方 MCP 通道缺 Vineflower，改用官网 jar + JBR 直接跑）
& java -jar C:\Users\xizxi\Apps\CraftAnything\vineflower-1.12.0.jar <解包的类目录> <输出目录>
```

命中类：`com.intellij.database.view.ui.DatabaseConfigEditorImpl`
- 100 个方法、22 个字段、21 个内部类
- 反编译产物 56,372 字节，落盘 `C:\Users\xizxi\Apps\CraftAnything\_vf_out\com\intellij\database\view\ui\DatabaseConfigEditorImpl.java`

## 从源码读到的确定值（observed，非推断）

| 位置 | 代码 | 含义 |
| --- | --- | --- |
| 左侧图标栏容器 | `panel.setBorder(Borders.empty(10))` | 图标栏四周内边距 10px |
| 图标标签 | `addIcon.setBorder(Borders.empty(0, 4))` | 图标左右各 4px |
| 上下分区 | `mySplitter.setBorder(Borders.customLine(JBColor.border(), 1, 0, 0, 0))` | 上方 1px 分隔线 |
| 页签 | `((JBTabbedPane)this.mySidePanels).setTabComponentInsets(null)` | 页签组件不加额外内边距 |
| 底部警告条 | `new CompoundBorder(Borders.customLine(OnePixelDivider.BACKGROUND, 1, 0, 0, 0), DsUiDefaults.DEFAULT_PANEL_BORDER)` | 1px 上边线 + 默认面板边框 |

结论：图标栏 10px 内边距、图标左右 4px、分隔线一律 1px —— 这三条是常量，可直接照抄，不需要按截图估。

## 说明

- `DatabaseConfigEditorImpl` 是编辑器外壳（图标栏 / 页签 / splitter / 底部按钮区），常规页的字段表单由各个 `AbstractDatabaseConfigurable` 子类构建，不在这个类里，也暂未在 impl 包检索到（可能在 `intellij.database.connectivity.jar`）。
- 表单里「控件高 27px、标签列 69px、行距 12/24」仍是截图量测值（见 `artifacts/datagrip-ref` 中的几何数据），未被源码证实。
