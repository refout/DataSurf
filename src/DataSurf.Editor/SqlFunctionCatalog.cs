namespace DataSurf.Editor;

/// <summary>PostgreSQL / PostGIS 函数补全目录。按类别分组，补全面板显示函数名与类别。</summary>
public static class SqlFunctionCatalog
{
    /// <summary>内置函数补全候选清单（按类别分组）。</summary>
    public static IReadOnlyList<SqlFunction> All { get; } = Build();

    private static IReadOnlyList<SqlFunction> Build()
    {
        var groups = new (string Category, string Names)[]
        {
            ("字符串", "ascii|bit_length|btrim|char_length|character_length|chr|concat|concat_ws|convert|convert_from|convert_to|decode|encode|format|initcap|left|length|lower|lpad|ltrim|md5|normalize|octet_length|overlay|parse_ident|position|quote_ident|quote_literal|quote_nullable|regexp_count|regexp_instr|regexp_like|regexp_match|regexp_matches|regexp_replace|regexp_split_to_array|regexp_split_to_table|regexp_substr|repeat|replace|reverse|right|rpad|rtrim|split_part|starts_with|string_to_array|string_to_table|strpos|substr|substring|to_ascii|to_hex|translate|trim|upper|unaccent|sha224|sha256|sha384|sha512|crc32|crc32c|digest|hmac|gen_random_uuid|uuid_generate_v1|uuid_generate_v1mc|uuid_generate_v3|uuid_generate_v4|uuid_generate_v5|uuid_nil|uuid_ns_dns|uuid_ns_oid|uuid_ns_url|uuid_ns_x500|citext|text|varchar|bpchar|name"),
            ("数学", "abs|cbrt|ceil|ceiling|degrees|div|exp|factorial|floor|gcd|lcm|ln|log|log10|min_scale|mod|pi|power|radians|random|round|scale|sign|sqrt|trunc|width_bucket|acos|acosd|asin|asind|atan|atand|atan2|atan2d|cos|cosd|cot|cotd|sin|sind|tan|tand|sinh|cosh|tanh|asinh|acosh|atanh|erf|erfc|gamma|lgamma|beta|int2|int4|int8|float4|float8|numeric|decimal|real|smallint|integer|bigint|money|cash|bit|varbit|bool|boolean"),
            ("日期时间", "age|clock_timestamp|current_date|current_time|current_timestamp|date_bin|date_part|date_trunc|extract|isfinite|justify_days|justify_hours|justify_interval|localtime|localtimestamp|make_date|make_interval|make_time|make_timestamp|make_timestamptz|now|statement_timestamp|timeofday|transaction_timestamp|to_char|to_date|to_number|to_timestamp|timezone|date_add|date_subtract|date_diff|epoch|julian|isodow|dow|doy|week|quarter|century|decade|millennium|microseconds|milliseconds|seconds|minutes|hours|days|months|years|timezone_hour|timezone_minute|overlaps|interval|timestamp|timestamptz|date|time|timetz|pg_sleep|pg_sleep_for|pg_sleep_until"),
            ("JSON", "json_agg|jsonb_agg|json_build_array|jsonb_build_array|json_build_object|jsonb_build_object|json_each|jsonb_each|json_each_text|jsonb_each_text|json_extract_path|jsonb_extract_path|json_extract_path_text|jsonb_extract_path_text|json_object|jsonb_object|json_object_agg|jsonb_object_agg|json_populate_record|jsonb_populate_record|json_populate_recordset|jsonb_populate_recordset|json_to_record|jsonb_to_record|json_to_recordset|jsonb_to_recordset|json_typeof|jsonb_typeof|json_array_length|jsonb_array_length|json_array_elements|jsonb_array_elements|json_array_elements_text|jsonb_array_elements_text|json_strip_nulls|jsonb_strip_nulls|jsonb_set|jsonb_set_lax|jsonb_insert|jsonb_pretty|jsonb_path_exists|jsonb_path_match|jsonb_path_query|jsonb_path_query_array|jsonb_path_query_first|jsonb_path_query_tz|jsonb_path_exists_tz|jsonb_path_match_tz|to_json|to_jsonb|jsonb|json|row_to_json|array_to_json|jsonb_object_keys|json_object_keys|jsonb_concat|jsonb_delete|jsonb_delete_path"),
            ("数组", "array_agg|array_append|array_cat|array_dims|array_fill|array_length|array_lower|array_ndims|array_position|array_positions|array_prepend|array_remove|array_replace|array_to_string|array_upper|cardinality|unnest|any|all|array_contains|array_overlap|array_sample|array_shuffle|array_sort|array_reverse|array_sum|array_max|array_min|array_distinct|array_compact|array_join|array_flatten|array_slice|array_repeat|array_zip|array_enumerate"),
            ("聚合与窗口", "avg|count|max|min|sum|every|bool_and|bool_or|bit_and|bit_or|bit_xor|corr|covar_pop|covar_samp|regr_avgx|regr_avgy|regr_count|regr_intercept|regr_r2|regr_slope|regr_sxx|regr_sxy|regr_syy|stddev|stddev_pop|stddev_samp|variance|var_pop|var_samp|percentile_cont|percentile_disc|mode|rank|dense_rank|row_number|ntile|lag|lead|first_value|last_value|nth_value|cume_dist|percent_rank"),
            ("网络与系统", "inet_client_addr|inet_client_port|inet_server_addr|inet_server_port|host|hostmask|netmask|network|masklen|set_masklen|abbrev|broadcast|family|inet_same_family|current_database|current_query|current_schema|current_schemas|current_setting|current_user|session_user|version|pg_backend_pid|pg_postmaster_start_time|pg_conf_load_time|pg_is_in_recovery|pg_current_wal_lsn|pg_wal_lsn_diff|pg_size_pretty|pg_total_relation_size|pg_relation_size|pg_database_size|pg_table_size|pg_indexes_size|pg_blocking_pids|pg_cancel_backend|pg_terminate_backend|pg_reload_conf|pg_stat_file|pg_ls_dir|pg_notify|pg_advisory_lock|pg_try_advisory_lock"),
            ("PostGIS", "ST_AsText|ST_AsBinary|ST_AsEWKT|ST_AsEWKB|ST_AsGeoJSON|ST_GeomFromText|ST_GeomFromWKB|ST_GeomFromEWKT|ST_GeomFromGeoJSON|ST_SetSRID|ST_SRID|ST_Transform|ST_Area|ST_Length|ST_Perimeter|ST_Distance|ST_DWithin|ST_Contains|ST_Within|ST_Intersects|ST_Disjoint|ST_Touches|ST_Crosses|ST_Overlaps|ST_Covers|ST_CoveredBy|ST_Equals|ST_Relate|ST_Intersection|ST_Union|ST_Difference|ST_SymDifference|ST_Buffer|ST_Centroid|ST_PointOnSurface|ST_Envelope|ST_ConvexHull|ST_Boundary|ST_Simplify|ST_SimplifyPreserveTopology|ST_SnapToGrid|ST_IsValid|ST_IsValidReason|ST_IsSimple|ST_IsEmpty|ST_NPoints|ST_NumGeometries|ST_GeometryN|ST_X|ST_Y|ST_Z|ST_M|ST_MakePoint|ST_MakeLine|ST_MakePolygon|ST_MakeEnvelope|ST_StartPoint|ST_EndPoint|ST_Length2D|ST_3DLength|ST_3DDistance|ST_3DIntersects|ST_Expand|ST_Rotate|ST_Scale|ST_Translate|ST_Affine|ST_Force2D|ST_Force3D|ST_Force4D|ST_Zmflag|ST_NDims|ST_CoordDim|ST_GeometryType|ST_HasArc|ST_CurveToLine|ST_LineToCurve|ST_Segmentize|ST_LineInterpolatePoint|ST_LineLocatePoint|ST_LineSubstring|ST_ClosestPoint|ST_ShortestLine|ST_MaxDistance|ST_LongestLine|ST_Dump|ST_DumpPoints|ST_DumpRings|ST_Polygonize|ST_BuildArea|ST_VoronoiPolygons|ST_DelaunayTriangles|ST_ConcaveHull|ST_ClusterDBSCAN|ST_ClusterKMeans|ST_AsMVT|ST_AsMVTGeom|ST_TileEnvelope|ST_GeoHash|ST_PointFromGeoHash|ST_Snap|ST_RemoveRepeatedPoints|ST_Reverse|ST_ForceSFS|ST_ForceRHR|ST_ForcePolygonCCW"),
        };

        var all = new List<SqlFunction>(512);
        foreach (var (category, names) in groups)
        {
            foreach (var name in names.Split('|', StringSplitOptions.RemoveEmptyEntries))
            {
                all.Add(new SqlFunction(name, category));
            }
        }

        return all;
    }
}

/// <summary>一个函数补全项：函数名与所属类别。</summary>
/// <param name="Name">函数名。</param>
/// <param name="Category">函数类别（字符串、数学、日期时间等）。</param>
public sealed record SqlFunction(string Name, string Category);
