using Avalonia.Controls;
using DataSurf.Abstractions;

namespace DataSurf.Desktop.Schema.Tree;
/// <summary>
/// 对象/容器右键菜单装配与回调派发：分组菜单、复制/粘贴、脚本生成与各动作入口。
/// </summary>
internal sealed partial class SchemaTree
{

    private ContextMenu BuildRoleGroupMenu(IDbSession session)
    {
        var menu = new ContextMenu();
        var manage = new MenuItem { Header = "管理角色和用户…", Icon = Icons.View("role", Tokens.IconSize, Palette.Muted) };
        manage.Click += async (_, _) => await _manageRoles!(session);
        menu.Items.Add(manage);
        var refresh = new MenuItem { Header = "刷新", Icon = Icons.View("refresh", Tokens.IconSize, Palette.Muted) };
        refresh.Click += async (_, _) =>
        {
            if (_reload is not null)
            {
                await _reload();
            }
        };
        menu.Items.Add(refresh);
        return menu;
    }

    private ContextMenu BuildDatabaseMenu(string database)
    {
        var menu = new ContextMenu();
        var refresh = new MenuItem { Header = "刷新", Icon = Icons.View("refresh", Tokens.IconSize, Palette.Muted) };
        refresh.Click += async (_, _) =>
        {
            if (_reload is not null)
            {
                await _reload();
            }
        };
        menu.Items.Add(refresh);

        var create = new MenuItem { Header = "新建", Icon = Icons.View("plus", Tokens.IconSize, Palette.Muted) };
        if (_newTable is not null)
        {
            var table = new MenuItem { Header = "表…", Icon = Icons.View("table", Tokens.IconSize, Palette.Muted) };
            table.Click += async (_, _) => await _newTable(string.Empty);
            create.Items.Add(table);
        }

        if (_newDatabase is not null)
        {
            var newDatabaseItem = new MenuItem { Header = "数据库…", Icon = Icons.View("database", Tokens.IconSize, Palette.Muted) };
            newDatabaseItem.Click += async (_, _) => await _newDatabase();
            create.Items.Add(newDatabaseItem);
        }

        if (_newSchema is not null)
        {
            var newSchemaItem = new MenuItem { Header = "模式…", Icon = Icons.View("folder", Tokens.IconSize, Palette.Muted) };
            newSchemaItem.Click += async (_, _) => await _newSchema();
            create.Items.Add(newSchemaItem);
        }

        if (_newSequence is not null)
        {
            var newSequenceItem = new MenuItem { Header = "序列…", Icon = Icons.View("sequence", Tokens.IconSize, Palette.Muted) };
            newSequenceItem.Click += async (_, _) => await _newSequence(string.Empty);
            create.Items.Add(newSequenceItem);
        }

        if (_newRoutine is not null)
        {
            var functionItem = new MenuItem { Header = "函数…", Icon = Icons.View("function", Tokens.IconSize, Palette.Muted) };
            functionItem.Click += async (_, _) => await _newRoutine(string.Empty, false);
            var procedureItem = new MenuItem { Header = "过程…", Icon = Icons.View("function", Tokens.IconSize, Palette.Muted) };
            procedureItem.Click += async (_, _) => await _newRoutine(string.Empty, true);
            create.Items.Add(functionItem);
            create.Items.Add(procedureItem);
        }

        if (_newType is not null)
        {
            var typeItem = new MenuItem { Header = "类型…", Icon = Icons.View("tag", Tokens.IconSize, Palette.Muted) };
            typeItem.Click += async (_, _) => await _newType(string.Empty, "type");
            var domainItem = new MenuItem { Header = "域…", Icon = Icons.View("tag", Tokens.IconSize, Palette.Muted) };
            domainItem.Click += async (_, _) => await _newType(string.Empty, "domain");
            create.Items.Add(typeItem);
            create.Items.Add(domainItem);
        }

        if (create.Items.Count > 0)
        {
            menu.Items.Add(create);
        }

        if (_modifyDatabase is not null)
        {
            var modify = new MenuItem { Header = "修改数据库…", Icon = Icons.View("settings", Tokens.IconSize, Palette.Muted) };
            modify.Click += async (_, _) => await _modifyDatabase();
            menu.Items.Add(modify);

            // DatabaseView.Alterations.ModifyGrants：授权编辑面板复用数据库编辑器，
            // 入口从数据库节点右键挂出，面板内增删授权行走既有 Grants 链路。
            var grants = new MenuItem { Header = "修改授权…", Icon = Icons.View("shield", Tokens.IconSize, Palette.Muted) };
            grants.Click += async (_, _) => await _modifyDatabase();
            menu.Items.Add(grants);
        }

        var clipboard = new MenuItem { Header = "复制/粘贴", Icon = Icons.View("file-text", Tokens.IconSize, Palette.Muted) };
        var copy = new MenuItem { Header = "复制名称" };
        copy.Click += async (_, _) =>
        {
            var ok = await ClipboardText.SetAsync(_view, database);
            _report(ok ? "已复制 " + database : "复制失败：剪贴板不可用");
        };
        clipboard.Items.Add(copy);
        menu.Items.Add(clipboard);
        return menu;
    }

    private ContextMenu BuildSavedMenu(SavedConnection connection)
    {
        var menu = new ContextMenu();

        var connect = new MenuItem { Header = "连接", Icon = Icons.View("plug", Tokens.IconSize, Palette.Muted) };
        connect.Click += async (_, _) =>
        {
            if (_connectSaved is not null)
            {
                await _connectSaved(connection, null);
            }
        };
        menu.Items.Add(connect);

        if (_editConnection is not null)
        {
            var edit = new MenuItem { Header = "编辑连接…", Icon = Icons.View("settings", Tokens.IconSize, Palette.Muted) };
            edit.Click += async (_, _) => await _editConnection(connection);
            menu.Items.Add(edit);
        }

        var copySummary = new MenuItem { Header = "复制数据源摘要" };
        copySummary.Click += async (_, _) =>
        {
            var summary = BuildConnectionSummary(connection);
            var ok = await ClipboardText.SetAsync(_view, summary);
            _report(ok ? "已复制数据源摘要：" + connection.Name : "复制失败：剪贴板不可用");
        };
        menu.Items.Add(copySummary);

        if (_newDatabase is not null)
        {
            var newDatabase = new MenuItem { Header = "新建数据库…", Icon = Icons.View("database", Tokens.IconSize, Palette.Muted) };
            newDatabase.Click += async (_, _) => await _newDatabase();
            menu.Items.Add(newDatabase);
        }

        var refresh = new MenuItem { Header = "刷新", Icon = Icons.View("refresh", Tokens.IconSize, Palette.Muted) };
        refresh.Click += async (_, _) =>
        {
            if (_reload is not null)
            {
                await _reload();
            }
        };
        menu.Items.Add(refresh);

        menu.Items.Add(new Separator());

        if (_chooseSchemas is not null)
        {
            var contentLevel = new MenuItem { Header = "内容级别", Icon = Icons.View("folder", Tokens.IconSize, Palette.Muted) };
            var schemas = new MenuItem { Header = "选择显示的 schema…" };
            schemas.Click += async (_, _) => await _chooseSchemas(connection);
            contentLevel.Items.Add(schemas);
            menu.Items.Add(contentLevel);
        }

        var clipboard = new MenuItem { Header = "复制/粘贴", Icon = Icons.View("file-text", Tokens.IconSize, Palette.Muted) };
        var copy = new MenuItem { Header = "复制名称" };
        copy.Click += async (_, _) =>
        {
            var ok = await ClipboardText.SetAsync(_view, connection.Name);
            _report(ok ? "已复制 " + connection.Name : "复制失败：剪贴板不可用");
        };
        clipboard.Items.Add(copy);
        menu.Items.Add(clipboard);

        menu.Items.Add(new Separator());

        var disconnect = new MenuItem { Header = "断开连接", Icon = Icons.View("unplug", Tokens.IconSize, Palette.Muted) };
        disconnect.Click += async (_, _) =>
        {
            if (_disconnect is not null)
            {
                await _disconnect();
            }
        };
        menu.Items.Add(disconnect);

        if (_deactivateConnection is not null)
        {
            var deactivate = new MenuItem { Header = "停用数据源", Icon = Icons.View("unplug", Tokens.IconSize, Palette.Muted) };
            deactivate.Click += async (_, _) => await _deactivateConnection(connection);
            menu.Items.Add(deactivate);
        }

        if (_reactivateConnection is not null)
        {
            var reactivate = new MenuItem { Header = "激活数据源", Icon = Icons.View("plug", Tokens.IconSize, Palette.Muted) };
            reactivate.Click += async (_, _) => await _reactivateConnection(connection);
            menu.Items.Add(reactivate);
        }

        return menu;
    }

    private ContextMenu BuildContainerMenu(ContainerInfo container, IDbSession session)
    {
        var menu = new ContextMenu();

        var query = new MenuItem { Header = "新建查询", Icon = Icons.View("plus", Tokens.IconSize, Palette.Muted) };
        query.Click += (_, _) => _insertText?.Invoke("select * from \"" + container.Name + "\".\"\"");
        menu.Items.Add(query);

        if (_modifySchema is not null)
        {
            var modifySchema = new MenuItem { Header = "修改模式…", Icon = Icons.View("settings", Tokens.IconSize, Palette.Muted) };
            modifySchema.Click += async (_, _) => await _modifySchema(session, container.Name);
            menu.Opening += (_, _) =>
            {
                modifySchema.IsEnabled = session is { ReadOnly: false }
                                         && session.Descriptor.Has(Capabilities.SchemaEdit);
            };
            menu.Items.Add(modifySchema);
        }

        if (_newTable is not null)
        {
            var table = new MenuItem { Header = "新建表…", Icon = Icons.View("table", Tokens.IconSize, Palette.Muted) };
            table.Click += async (_, _) => await _newTable(container.Name);
            menu.Items.Add(table);
        }

        if (_newView is not null)
        {
            var view = new MenuItem { Header = "新建视图…", Icon = Icons.View("view", Tokens.IconSize, Palette.Muted) };
            view.Click += async (_, _) => await _newView(container.Name);
            menu.Items.Add(view);
        }

        if (_newSequence is not null)
        {
            var sequence = new MenuItem { Header = "新建序列…", Icon = Icons.View("sequence", Tokens.IconSize, Palette.Muted) };
            sequence.Click += async (_, _) => await _newSequence(container.Name);
            menu.Items.Add(sequence);
        }

        if (_newRoutine is not null)
        {
            var routine = new MenuItem { Header = "新建例程", Icon = Icons.View("function", Tokens.IconSize, Palette.Muted) };
            var function = new MenuItem { Header = "函数…" };
            function.Click += async (_, _) => await _newRoutine(container.Name, false);
            var procedure = new MenuItem { Header = "过程…" };
            procedure.Click += async (_, _) => await _newRoutine(container.Name, true);
            routine.Items.Add(function);
            routine.Items.Add(procedure);
            menu.Items.Add(routine);
        }

        if (_newTrigger is not null)
        {
            var trigger = new MenuItem { Header = "新建触发器…", Icon = Icons.View("trigger", Tokens.IconSize, Palette.Muted) };
            trigger.Click += async (_, _) => await _newTrigger(container.Name);
            menu.Items.Add(trigger);
        }

        if (_newType is not null)
        {
            var type = new MenuItem { Header = "新建类型…", Icon = Icons.View("type", Tokens.IconSize, Palette.Muted) };
            type.Click += async (_, _) => await _newType(container.Name, "type");
            menu.Items.Add(type);
            var domain = new MenuItem { Header = "新建域…", Icon = Icons.View("domain", Tokens.IconSize, Palette.Muted) };
            domain.Click += async (_, _) => await _newType(container.Name, "domain");
            menu.Items.Add(domain);
        }

        var refresh = new MenuItem { Header = "刷新", Icon = Icons.View("refresh", Tokens.IconSize, Palette.Muted) };
        refresh.Click += async (_, _) =>
        {
            if (_reload is not null)
            {
                await _reload();
            }
        };
        menu.Items.Add(refresh);

        var statistics = new MenuItem { Header = "模型统计…", Icon = Icons.View("folder", Tokens.IconSize, Palette.Muted) };
        statistics.Click += async (_, _) => await ShowModelStatistics(container, session);
        menu.Items.Add(statistics);

        var prefetch = new MenuItem { Header = "预取对象元数据" };
        prefetch.Click += async (_, _) => await PrefetchContainerAsync(container, session);
        menu.Items.Add(prefetch);

        var unload = new MenuItem { Header = "丢弃已加载缓存" };
        unload.Click += (_, _) => DiscardLoadedCache();
        menu.Items.Add(unload);

        menu.Items.Add(new Separator());

        var contentLevel = new MenuItem { Header = "内容级别", Icon = Icons.View("folder", Tokens.IconSize, Palette.Muted) };
        var hide = new MenuItem { Header = "隐藏此模式" };
        hide.Click += (_, _) =>
        {
            if (_hiddenChanged is null)
            {
                return;
            }

            var next = _hidden.Append(container.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            _hiddenChanged(next);
        };
        contentLevel.Items.Add(hide);

        if (_hidden.Count > 0)
        {
            var show = new MenuItem { Header = "显示全部模式 (" + _hidden.Count + ")" };
            show.Click += (_, _) => _hiddenChanged?.Invoke(Array.Empty<string>());
            contentLevel.Items.Add(show);
        }

        menu.Items.Add(contentLevel);

        if (session.Descriptor.Id.Equals("postgres", StringComparison.OrdinalIgnoreCase)
            && (_renameContainer is not null || _dropContainer is not null))
        {
            var objectOps = new MenuItem { Header = "对象操作", Icon = Icons.View("settings", Tokens.IconSize, Palette.Muted) };
            if (_renameContainer is not null)
            {
                var rename = new MenuItem { Header = "重命名模式…" };
                rename.Click += async (_, _) => await _renameContainer(session, container.Name);
                objectOps.Items.Add(rename);
            }

            if (_dropContainer is not null)
            {
                var drop = new MenuItem { Header = "删除模式…" };
                drop.Click += async (_, _) => await _dropContainer(session, container.Name);
                objectOps.Items.Add(drop);
            }

            menu.Opening += (_, _) =>
            {
                var canEdit = session is { ReadOnly: false } && session.Descriptor.Has(Capabilities.SchemaEdit);
                foreach (var item in objectOps.Items.OfType<MenuItem>())
                {
                    item.IsEnabled = canEdit;
                }
            };
            menu.Items.Add(objectOps);
        }

        var clipboard = new MenuItem { Header = "复制/粘贴", Icon = Icons.View("file-text", Tokens.IconSize, Palette.Muted) };
        var copy = new MenuItem { Header = "复制名称" };
        copy.Click += async (_, _) =>
        {
            var ok = await ClipboardText.SetAsync(_view, container.Name);
            _report(ok ? "已复制 " + container.Name : "复制失败：剪贴板不可用");
        };
        clipboard.Items.Add(copy);
        menu.Items.Add(clipboard);

        return menu;
    }

    private ContextMenu BuildColumnMenu(string column)
    {
        var menu = new ContextMenu();

        var copy = new MenuItem { Header = "复制列名" };
        copy.Click += async (_, _) =>
        {
            var ok = await ClipboardText.SetAsync(_view, column);
            _report(ok ? "已复制 " + column : "复制失败：剪贴板不可用");
        };
        menu.Items.Add(copy);

        var insert = new MenuItem { Header = "插入到编辑器" };
        insert.Click += (_, _) => _insertText?.Invoke(column);
        menu.Items.Add(insert);

        var dialect = _session?.Dialect ?? SqlDialects.For("ansi");
        var copyQuoted = new MenuItem { Header = "复制带引号列名" };
        copyQuoted.Click += async (_, _) =>
        {
            var text = dialect.Quote(column);
            var ok = await ClipboardText.SetAsync(_view, text);
            _report(ok ? "已复制 " + text : "复制失败：剪贴板不可用");
        };
        menu.Items.Add(copyQuoted);

        return menu;
    }

    /// <summary>
    /// 表/视图右键菜单壳：节点物化时不构建命令项，首次打开菜单时再按需装配，
    /// 大库上一次性挂几千份菜单是结构树首载的主要开销之一。
    /// </summary>
    private ContextMenu BuildObjectMenu(ObjectRef reference, IDbSession session)
    {
        var menu = new ContextMenu();
        var populated = false;
        menu.Opening += (_, _) =>
        {
            if (populated)
            {
                return;
            }

            populated = true;
            PopulateObjectMenu(menu, reference, session);
        };

        return menu;
    }

    /// <summary>对象右键菜单的命令项装配；按 DataGrip 的分组来，不把命令平铺成一列。</summary>
    private void PopulateObjectMenu(ContextMenu menu, ObjectRef reference, IDbSession session)
    {
        var canQuery = reference.Kind.Equals("table", StringComparison.OrdinalIgnoreCase)
                       || reference.Kind.Equals("view", StringComparison.OrdinalIgnoreCase);
        var isView = reference.Kind.Equals("view", StringComparison.OrdinalIgnoreCase);
        var isSequence = reference.Kind.Equals("sequence", StringComparison.OrdinalIgnoreCase);
        var isRoutine = reference.Kind.Equals("function", StringComparison.OrdinalIgnoreCase)
                        || reference.Kind.Equals("procedure", StringComparison.OrdinalIgnoreCase);
        var isTrigger = reference.Kind.Equals("trigger", StringComparison.OrdinalIgnoreCase);
        var isType = reference.Kind.Equals("type", StringComparison.OrdinalIgnoreCase)
                     || reference.Kind.Equals("domain", StringComparison.OrdinalIgnoreCase);

        var create = new MenuItem { Header = "新建", Icon = Icons.View("plus", Tokens.IconSize, Palette.Muted) };
        var newQuery = new MenuItem { Header = "新建查询" };
        newQuery.Click += (_, _) => _insertText?.Invoke("select * from " + Qualified(reference.Container, reference.Name));
        create.Items.Add(newQuery);
        if (_newTable is not null && !isView)
        {
            var table = new MenuItem { Header = "表…", Icon = Icons.View("table", Tokens.IconSize, Palette.Muted) };
            table.Click += async (_, _) => await _newTable(reference.Container);
            create.Items.Add(table);
        }

        if (_newView is not null && !isView)
        {
            var view = new MenuItem { Header = "视图…", Icon = Icons.View("view", Tokens.IconSize, Palette.Muted) };
            view.Click += async (_, _) => await _newView(reference.Container);
            create.Items.Add(view);
        }

        menu.Items.Add(create);

        if (!isView && _editSchema is not null)
        {
            var editSchema = new MenuItem { Header = "修改表…", Icon = Icons.View("table", Tokens.IconSize, Palette.Muted) };
            editSchema.Click += (_, _) => _editSchema(reference);
            menu.Opening += (_, _) =>
            {
                var canEdit = _session is { ReadOnly: false }
                              && _session.Descriptor.Has(Capabilities.SchemaEdit);
                editSchema.IsEnabled = canEdit;
            };
            menu.Items.Add(editSchema);
        }
        else if (isView && _modifyView is not null)
        {
            var modifyView = new MenuItem { Header = "修改视图…", Icon = Icons.View("view", Tokens.IconSize, Palette.Muted) };
            modifyView.Click += async (_, _) => await _modifyView(session, reference);
            menu.Opening += (_, _) =>
            {
                modifyView.IsEnabled = session is { ReadOnly: false }
                                       && session.Descriptor.Has(Capabilities.SchemaEdit);
            };
            menu.Items.Add(modifyView);
        }
        else if (isSequence && _modifySequence is not null)
        {
            var modifySequence = new MenuItem { Header = "修改序列…", Icon = Icons.View("sequence", Tokens.IconSize, Palette.Muted) };
            modifySequence.Click += async (_, _) => await _modifySequence(session, reference);
            menu.Opening += (_, _) =>
            {
                modifySequence.IsEnabled = session is { ReadOnly: false }
                                           && session.Descriptor.Has(Capabilities.SchemaEdit);
            };
            menu.Items.Add(modifySequence);
        }
        else if (isRoutine && _modifyRoutine is not null)
        {
            var isProcedure = reference.Kind.Equals("procedure", StringComparison.OrdinalIgnoreCase);
            var modifyRoutine = new MenuItem
            {
                Header = isProcedure ? "修改过程…" : "修改函数…",
                Icon = Icons.View("function", Tokens.IconSize, Palette.Muted),
            };
            modifyRoutine.Click += async (_, _) => await _modifyRoutine(session, reference);
            menu.Opening += (_, _) =>
            {
                modifyRoutine.IsEnabled = session is { ReadOnly: false }
                                          && session.Descriptor.Has(Capabilities.SchemaEdit);
            };
            menu.Items.Add(modifyRoutine);
        }
        else if (isType && _modifyType is not null)
        {
            var modifyType = new MenuItem
            {
                Header = reference.Kind.Equals("domain", StringComparison.OrdinalIgnoreCase) ? "修改域…" : "修改类型…",
                Icon = Icons.View(reference.Kind.Equals("domain", StringComparison.OrdinalIgnoreCase) ? "domain" : "type", Tokens.IconSize, Palette.Muted),
            };
            modifyType.Click += async (_, _) => await _modifyType(session, reference);
            menu.Opening += (_, _) =>
            {
                modifyType.IsEnabled = session is { ReadOnly: false }
                                       && session.Descriptor.Has(Capabilities.SchemaEdit);
            };
            menu.Items.Add(modifyType);

            if (_dropType is not null)
            {
                var dropType = new MenuItem { Header = "删除…", Icon = Icons.View("trash", Tokens.IconSize, Palette.Muted) };
                dropType.Click += async (_, _) => await _dropType(session, reference);
                menu.Opening += (_, _) =>
                {
                    dropType.IsEnabled = session is { ReadOnly: false }
                                         && session.Descriptor.Has(Capabilities.SchemaEdit);
                };
                menu.Items.Add(dropType);
            }
        }
        else if (isTrigger && _modifyTrigger is not null)
        {
            var modifyTrigger = new MenuItem { Header = "修改触发器…", Icon = Icons.View("trigger", Tokens.IconSize, Palette.Muted) };
            modifyTrigger.Click += async (_, _) => await _modifyTrigger(session, reference);
            menu.Opening += (_, _) =>
            {
                modifyTrigger.IsEnabled = session is { ReadOnly: false }
                                          && session.Descriptor.Has(Capabilities.SchemaEdit);
            };
            menu.Items.Add(modifyTrigger);

            if (_dropTrigger is not null)
            {
                var dropTrigger = new MenuItem { Header = "删除触发器…", Icon = Icons.View("trash", Tokens.IconSize, Palette.Muted) };
                dropTrigger.Click += async (_, _) => await _dropTrigger(session, reference);
                menu.Opening += (_, _) =>
                {
                    dropTrigger.IsEnabled = session is { ReadOnly: false }
                                             && session.Descriptor.Has(Capabilities.SchemaEdit);
                };
                menu.Items.Add(dropTrigger);
            }
        }

        var clipboard = new MenuItem { Header = "复制/粘贴", Icon = Icons.View("file-text", Tokens.IconSize, Palette.Muted) };
        var copy = new MenuItem { Header = "复制名称" };
        copy.Click += async (_, _) =>
        {
            var text = string.IsNullOrEmpty(reference.Container)
                ? reference.Name
                : reference.Container + "." + reference.Name;
            var ok = await ClipboardText.SetAsync(_view, text);
            _report(ok ? "已复制 " + text : "复制失败：剪贴板不可用");
        };
        clipboard.Items.Add(copy);

        var copyQualified = new MenuItem { Header = "复制限定名" };
        copyQualified.Click += async (_, _) =>
        {
            var text = Qualified(reference.Container, reference.Name);
            var ok = await ClipboardText.SetAsync(_view, text);
            _report(ok ? "已复制 " + text : "复制失败：剪贴板不可用");
        };
        clipboard.Items.Add(copyQualified);

        var copyUnqualified = new MenuItem { Header = "复制未限定名" };
        copyUnqualified.Click += async (_, _) =>
        {
            var ok = await ClipboardText.SetAsync(_view, reference.Name);
            _report(ok ? "已复制 " + reference.Name : "复制失败：剪贴板不可用");
        };
        clipboard.Items.Add(copyUnqualified);

        var copyQuoted = new MenuItem { Header = "复制带引号限定名" };
        copyQuoted.Click += async (_, _) =>
        {
            var text = SchemaActions.QuoteQualified(session.Dialect, reference.Container, reference.Name);
            var ok = await ClipboardText.SetAsync(_view, text);
            _report(ok ? "已复制 " + text : "复制失败：剪贴板不可用");
        };
        clipboard.Items.Add(copyQuoted);

        var unquote = new MenuItem { Header = "去除名称引号" };
        unquote.Click += async (_, _) =>
        {
            var clipboardText = await ClipboardText.TryGetAsync(_view);
            var source = string.IsNullOrWhiteSpace(clipboardText)
                ? SchemaActions.QuoteQualified(session.Dialect, reference.Container, reference.Name)
                : clipboardText!;
            var plain = SchemaActions.Unquote(source);
            var ok = await ClipboardText.SetAsync(_view, plain);
            _report(ok ? "已去除引号：" + plain : "复制失败：剪贴板不可用");
        };
        clipboard.Items.Add(unquote);

        var copyServerDdl = new MenuItem { Header = "复制服务器原文 DDL" };
        copyServerDdl.Click += async (_, _) =>
        {
            try
            {
                var definition = await session.GetObjectDefinitionAsync(reference.Container, reference.Name, CancellationToken.None);
                if (string.IsNullOrWhiteSpace(definition))
                {
                    _report("服务器没有返回 " + reference.Name + " 的原文定义");
                    return;
                }

                var ok = await ClipboardText.SetAsync(_view, definition);
                _report(ok ? "已复制服务器原文 DDL：" + reference.Name : "复制失败：剪贴板不可用");
            }
            catch (ProviderException ex)
            {
                _report("读取原文定义失败：" + ex.Message);
            }
        };
        clipboard.Items.Add(copyServerDdl);

        if (canQuery)
        {
            var copyColumns = new MenuItem { Header = "复制列清单" };
            copyColumns.Click += async (_, _) =>
            {
                try
                {
                    var columns = await session.GetColumnsAsync(reference.Container, reference.Name, CancellationToken.None);
                    var text = string.Join(", ", columns.Select(column => column.Name));
                    var ok = await ClipboardText.SetAsync(_view, text);
                    _report(ok ? "已复制 " + columns.Count + " 个列名" : "复制失败：剪贴板不可用");
                }
                catch (ProviderException ex)
                {
                    _report("读取列失败：" + ex.Message);
                }
            };
            clipboard.Items.Add(copyColumns);

            var copyDdl = new MenuItem { Header = "复制 DDL" };
            copyDdl.Click += async (_, _) =>
            {
                try
                {
                    var columns = await session.GetColumnsAsync(reference.Container, reference.Name, CancellationToken.None);
                    var ddl = DataSurf.Core.Schema.Ddl.TableDdlGenerator.CreateTable(
                        reference.Container,
                        reference.Name,
                        columns,
                        session.Dialect);
                    var ok = await ClipboardText.SetAsync(_view, ddl);
                    _report(ok ? "已复制 " + reference.Name + " 的 DDL" : "复制失败：剪贴板不可用");
                }
                catch (ProviderException ex)
                {
                    _report("生成 DDL 失败：" + ex.Message);
                }
            };
            clipboard.Items.Add(copyDdl);
        }

        menu.Items.Add(clipboard);

        var edit = new MenuItem { Header = "编辑数据", IsVisible = false, Icon = Icons.View("table", Tokens.IconSize, Palette.Muted) };
        edit.Click += (_, _) => _openTable(reference.Container, reference.Name);
        menu.Items.Add(edit);
        menu.Opening += async (_, _) =>
        {
            if (!edit.IsVisible && await CanEditAsync(reference))
            {
                edit.IsVisible = true;
            }
        };

        var refresh = new MenuItem { Header = "刷新", Icon = Icons.View("refresh", Tokens.IconSize, Palette.Muted) };
        refresh.Click += async (_, _) =>
        {
            if (_reload is not null)
            {
                await _reload();
            }
        };
        menu.Items.Add(refresh);

        var forceRefresh = new MenuItem { Header = "强制刷新（重读元数据）", Icon = Icons.View("refresh", Tokens.IconSize, Palette.Muted) };
        forceRefresh.Click += async (_, _) => await ForceRefreshAsync();
        menu.Items.Add(forceRefresh);

        var refreshFragment = new MenuItem { Header = "刷新此对象" };
        refreshFragment.Click += async (_, _) =>
        {
            try
            {
                await RefreshObjectFragmentAsync(reference, session);
            }
            catch (ProviderException ex)
            {
                _report("刷新对象失败：" + ex.Message);
            }
        };
        menu.Items.Add(refreshFragment);

        menu.Items.Add(new Separator());

        var objectOps = new MenuItem { Header = "对象操作", Icon = Icons.View("settings", Tokens.IconSize, Palette.Muted) };
        if (canQuery && _renameObject is not null)
        {
            var rename = new MenuItem { Header = isView ? "重命名视图…" : "重命名表…" };
            rename.Click += async (_, _) => await _renameObject(session, reference);
            objectOps.Items.Add(rename);
        }

        if ((canQuery || isSequence) && _dropObject is not null)
        {
            var drop = new MenuItem
            {
                Header = isSequence ? "删除序列…" : isView ? "删除视图…" : "删除表…",
            };
            drop.Click += async (_, _) => await _dropObject(session, reference);
            objectOps.Items.Add(drop);
        }

        if (objectOps.Items.Count > 0)
        {
            menu.Opening += (_, _) =>
            {
                var canEdit = session is { ReadOnly: false } && session.Descriptor.Has(Capabilities.SchemaEdit);
                foreach (var item in objectOps.Items.OfType<MenuItem>())
                {
                    item.IsEnabled = canEdit;
                }
            };
            menu.Items.Add(objectOps);
        }

        menu.Items.Add(new Separator());

        var docs = new MenuItem { Header = "快速文档", Icon = Icons.View("file-text", Tokens.IconSize, Palette.Muted) };
        docs.Click += (_, _) => _ = _openDefinition(reference);
        menu.Items.Add(docs);

        var navigation = new MenuItem { Header = "导航", Icon = Icons.View("folder", Tokens.IconSize, Palette.Muted) };
        var open = new MenuItem { Header = "打开数据", IsVisible = canQuery };
        open.Click += (_, _) => _openTable(reference.Container, reference.Name);
        navigation.Items.Add(open);

        var openDdlConsole = new MenuItem { Header = "在控制台打开 DDL" };
        openDdlConsole.Click += async (_, _) => await OpenDdlInConsoleAsync(reference, session);
        navigation.Items.Add(openDdlConsole);

        var openQueryConsole = new MenuItem { Header = "在控制台打开查询" };
        openQueryConsole.Click += (_, _) => OpenObjectQueryInConsole(reference, session);
        navigation.Items.Add(openQueryConsole);

        if (canQuery)
        {
            var usages = new MenuItem { Header = "查找用法" };
            usages.Click += (_, _) =>
            {
                if (session is null)
                {
                    _report("尚未连接");
                    return;
                }

                var owner = TopLevel.GetTopLevel(_view) as Window;
                UsageResultsPanel.Show(owner, session, reference.Container, reference.Name,
                    hit => JumpFromUsageHit(session, hit));
                _report("已打开用法结果：" + reference.Name);
            };
            navigation.Items.Add(usages);

            var family = new MenuItem { Header = "相关对象（家族）…" };
            family.Click += async (_, _) => await ShowFamilyAsync(reference, session);
            navigation.Items.Add(family);

            var joinAcross = new MenuItem { Header = "跨数据源联表…" };
            joinAcross.Click += (_, _) =>
            {
                var openCount = _openSessionCount?.Invoke() ?? 1;
                _report(CrossSourceGuard.Describe(openCount));
            };
            navigation.Items.Add(joinAcross);
        }

        if (canQuery)
        {
            var expand = new MenuItem { Header = "展开列清单" };
            expand.Click += async (_, _) => await ExpandColumnsAsync(reference);
            navigation.Items.Add(expand);

            var diff = new MenuItem { Header = "与另一张表比较内容…" };
            diff.Click += async (_, _) => await CompareWithOtherTableAsync(reference, session);
            navigation.Items.Add(diff);
        }

        menu.Items.Add(navigation);

        menu.Items.Add(new Separator());

        var scripts = new MenuItem { Header = "SQL 脚本", Icon = Icons.View("terminal", Tokens.IconSize, Palette.Muted) };
        if (canQuery)
        {
            var select = new MenuItem { Header = "生成 SELECT" };
            select.Click += (_, _) => _generateSelect(reference);
            scripts.Items.Add(select);

            var dialect = session.Dialect;
            var scriptTarget = dialect.Quote(reference.Container) + "." + dialect.Quote(reference.Name);

            var count = new MenuItem { Header = "生成 COUNT(*)" };
            count.Click += (_, _) => _insertText?.Invoke(
                "select count(*) from " + scriptTarget + ";");
            scripts.Items.Add(count);

            var preview = new MenuItem { Header = "生成前 100 行" };
            preview.Click += (_, _) => _insertText?.Invoke(
                dialect.Page("select * from " + scriptTarget, 100, 0) + ";");
            scripts.Items.Add(preview);

            var truncate = new MenuItem { Header = "生成 TRUNCATE" };
            truncate.Click += (_, _) => _insertText?.Invoke(dialect.Truncate(scriptTarget));
            scripts.Items.Add(truncate);

            if (_insertText is not null)
            {
                var insert = new MenuItem { Header = "生成 INSERT" };
                insert.Click += async (_, _) =>
                {
                    try
                    {
                        var columns = await session.GetColumnsAsync(reference.Container, reference.Name, CancellationToken.None);
                        _insertText(DataSurf.Core.Schema.Ddl.InsertTemplateGenerator.Create(
                            reference.Container,
                            reference.Name,
                            columns));
                        _report("已生成 " + reference.Name + " 的 INSERT");
                    }
                    catch (ProviderException ex)
                    {
                        _report("生成 INSERT 失败：" + ex.Message);
                    }
                };
                scripts.Items.Add(insert);
            }

            if (!isView)
            {
                var copyTable = new MenuItem { Header = "复制表" };
                var copyEmpty = new MenuItem { Header = "生成建表脚本（空表）…" };
                copyEmpty.Click += async (_, _) => await CopyTableAsync(reference, session, withData: false);
                var copyData = new MenuItem { Header = "生成建表脚本（含数据）…" };
                copyData.Click += async (_, _) => await CopyTableAsync(reference, session, withData: true);
                copyTable.Items.Add(copyEmpty);
                copyTable.Items.Add(copyData);
                scripts.Items.Add(copyTable);
            }
        }

        if (isRoutine)
        {
            var call = new MenuItem { Header = "生成调用语句" };
            call.Click += (_, _) =>
            {
                var statement = SchemaActions.RoutineCall(session.Dialect, reference.Container, reference.Name, reference.Kind);
                _insertText?.Invoke(statement);
                _report("已生成 " + reference.Name + " 的调用语句");
            };
            scripts.Items.Add(call);
        }

        if (scripts.Items.Count > 0)
        {
            menu.Items.Add(scripts);
        }

        if (canQuery && _importData is not null)
        {
            var importExport = new MenuItem { Header = "导入/导出", Icon = Icons.View("download", Tokens.IconSize, Palette.Muted) };
            var import = new MenuItem { Header = "导入数据…" };
            import.Click += (_, _) => _importData(reference);
            importExport.Items.Add(import);
            menu.Opening += (_, _) =>
            {
                import.IsEnabled = _session is { ReadOnly: false };
            };
            menu.Items.Add(importExport);
        }

        if (_runAction is not null)
        {
            var bound = DataSurf.Core.Actions.CustomActionStore.Default.List()
                .Where(action => action.Scope == "node"
                                 && string.Equals(action.Schema, reference.Container, StringComparison.OrdinalIgnoreCase)
                                 && string.Equals(action.Table, reference.Name, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (bound.Length > 0)
            {
                var tools = new MenuItem { Header = "自定义动作" };
                foreach (var action in bound)
                {
                    var item = new MenuItem { Header = action.Name };
                    var captured = action;
                    item.Click += (_, _) => _runAction(captured, reference);
                    tools.Items.Add(item);
                }

                menu.Items.Add(tools);
            }
        }

        AddDdlMenuItems(menu, reference, session);
        AddHierarchyMenuItems(menu, reference, session);
        AddAlterMenuItems(menu, reference, session);
    }

    private static string Qualified(string container, string name) =>
        "\"" + container.Replace("\"", "\"\"", StringComparison.Ordinal)
        + "\".\"" + name.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    /// <summary>可编辑 = 非只读会话 + 表（不是视图）+ 有主键；查不到就当不能改。</summary>
    private async Task<bool> CanEditAsync(ObjectRef reference)
    {
        if (_session is not { ReadOnly: false }
            || !reference.Kind.Equals("table", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            var columns = await _session.GetColumnsAsync(reference.Container, reference.Name, CancellationToken.None);
            return columns.Any(static column => column.IsPrimaryKey);
        }
        catch (ProviderException)
        {
            return false;
        }
    }
}
