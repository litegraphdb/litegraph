namespace LiteGraph.GraphRepositories.Sqlite.Queries
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Specialized;
    using System.Linq;
    using System.Text;
    using System.Threading.Tasks;
    using ExpressionTree;
    using LiteGraph.Serialization;
    using SQLitePCL;

    internal static class NodeQueries
    {
        internal static string TimestampFormat = "yyyy-MM-dd HH:mm:ss.ffffff";

        internal static Serializer Serializer = new Serializer();

        internal static string Insert(Node node)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));

            string ret = string.Empty;

            string data = null;
            if (node.Data != null) data = Sanitizer.SanitizeJson(Serializer.SerializeJson(node.Data, false));

            ret +=
                "INSERT INTO 'nodes' " +
                "(guid, tenantguid, graphguid, name, data, createdutc, lastupdateutc) VALUES " +
                "('" + node.GUID + "', " +
                "'" + node.TenantGUID + "', " +
                "'" + node.GraphGUID + "', " +
                "'" + Sanitizer.Sanitize(node.Name) + "', " +
                (!String.IsNullOrEmpty(data) ? "'" + data + "', " : "NULL, ") +
                "'" + node.CreatedUtc.ToString(TimestampFormat) + "', " +
                "'" + node.LastUpdateUtc.ToString(TimestampFormat) + "'); ";

            if (node.Labels != null && node.Labels.Count > 0)
            {
                List<LabelMetadata> labels = LabelMetadata.FromListString(
                    node.TenantGUID,
                    node.GraphGUID,
                    node.GUID,
                    null,
                    node.Labels);

                foreach (LabelMetadata label in labels)
                {
                    ret +=
                        "INSERT INTO 'labels' " +
                        "(guid, tenantguid, graphguid, nodeguid, edgeguid, label, createdutc, lastupdateutc) VALUES " +
                        "('" + label.GUID + "', " +
                        "'" + node.TenantGUID + "', " +
                        "'" + node.GraphGUID + "', " +
                        "'" + node.GUID + "', " +
                        (label.EdgeGUID.HasValue ? "'" + label.EdgeGUID + "'" : "NULL") + ", " +
                        "'" + Sanitizer.Sanitize(label.Label) + "', " +
                        "'" + label.CreatedUtc.ToString(TimestampFormat) + "', " +
                        "'" + label.LastUpdateUtc.ToString(TimestampFormat) + "'); ";
                }
            }

            if (node.Tags != null && node.Tags.Count > 0)
            {
                List<TagMetadata> tags = TagMetadata.FromNameValueCollection(
                    node.TenantGUID,
                    node.GraphGUID,
                    node.GUID,
                    null,
                    node.Tags);

                foreach (TagMetadata tag in tags)
                {
                    ret +=
                        "INSERT INTO 'tags' " +
                        "(guid, tenantguid, graphguid, nodeguid, edgeguid, tagkey, tagvalue, createdutc, lastupdateutc) VALUES " +
                        "('" + tag.GUID + "', " +
                        "'" + node.TenantGUID + "', " +
                        "'" + node.GraphGUID + "', " +
                        "'" + node.GUID + "', " +
                        (tag.EdgeGUID.HasValue ? "'" + tag.EdgeGUID + "'" : "NULL") + ", " +
                        "'" + Sanitizer.Sanitize(tag.Key) + "', " +
                        "'" + Sanitizer.Sanitize(tag.Value) + "', " +
                        "'" + tag.CreatedUtc.ToString("yyyy-MM-dd HH:mm:ss.fffffff") + "', " +
                        "'" + tag.LastUpdateUtc.ToString("yyyy-MM-dd HH:mm:ss.fffffff") + "'); ";
                }
            }

            if (node.Vectors != null && node.Vectors.Count > 0)
            {
                foreach (VectorMetadata vector in node.Vectors)
                {
                    string vectorsString = string.Empty;
                    if (vector.Vectors != null && vector.Vectors.Count > 0)
                    {
                        vectorsString = Converters.BytesToHex(Converters.VectorToBlob(vector.Vectors));
                    }

                    ret +=
                        "INSERT INTO 'vectors' " +
                        "(guid, tenantguid, graphguid, nodeguid, edgeguid, model, dimensionality, content, embeddings, createdutc, lastupdateutc) VALUES " +
                        "('" + vector.GUID + "', " +
                        "'" + node.TenantGUID + "', " +
                        "'" + node.GraphGUID + "', " +
                        "'" + node.GUID + "', " +
                        (vector.EdgeGUID.HasValue ? "'" + vector.EdgeGUID + "'" : "NULL") + ", " +
                        "'" + Sanitizer.Sanitize(vector.Model) + "', " +
                        vector.Dimensionality + ", " +
                        "'" + Sanitizer.Sanitize(vector.Content) + "', " +
                        vectorsString + ", " +
                        "'" + vector.CreatedUtc.ToString("yyyy-MM-dd HH:mm:ss.fffffff") + "', " +
                        "'" + vector.LastUpdateUtc.ToString("yyyy-MM-dd HH:mm:ss.fffffff") + "'); ";
                }
            }

            ret +=
                "SELECT * FROM 'nodes' WHERE "
                + "guid = '" + node.GUID + "' "
                + "AND tenantguid = '" + node.TenantGUID + "' "
                + "AND graphguid = '" + node.GraphGUID + "';";

            return ret;
        }

        internal static string InsertMany(Guid tenantGuid, List<Node> nodes)
        {
            if (nodes == null || nodes.Count == 0) return string.Empty;

            StringBuilder ret = new StringBuilder();

            // Collect all nodes data
            List<string> nodeValues = new List<string>();
            List<string> labelValues = new List<string>();
            List<string> tagValues = new List<string>();
            List<string> vectorValues = new List<string>();

            foreach (Node node in nodes)
            {
                if (node.TenantGUID != tenantGuid) node.TenantGUID = tenantGuid;

                string data = null;
                if (node.Data != null) data = Sanitizer.SanitizeJson(Serializer.SerializeJson(node.Data, false));

                // Add node value
                nodeValues.Add(
                    "('" + node.GUID + "', " +
                    "'" + node.TenantGUID + "', " +
                    "'" + node.GraphGUID + "', " +
                    "'" + Sanitizer.Sanitize(node.Name) + "', " +
                    (!String.IsNullOrEmpty(data) ? "'" + data + "'" : "NULL") + ", " +
                    "'" + node.CreatedUtc.ToString(TimestampFormat) + "', " +
                    "'" + node.LastUpdateUtc.ToString(TimestampFormat) + "')");

                // Collect labels
                if (node.Labels != null && node.Labels.Count > 0)
                {
                    List<LabelMetadata> labels = LabelMetadata.FromListString(
                        node.TenantGUID,
                        node.GraphGUID,
                        node.GUID,
                        null,
                        node.Labels);

                    foreach (LabelMetadata label in labels)
                    {
                        labelValues.Add(
                            "('" + label.GUID + "', " +
                            "'" + node.TenantGUID + "', " +
                            "'" + node.GraphGUID + "', " +
                            "'" + node.GUID + "', " +
                            "NULL, " +
                            "'" + Sanitizer.Sanitize(label.Label) + "', " +
                            "'" + label.CreatedUtc.ToString(TimestampFormat) + "', " +
                            "'" + label.LastUpdateUtc.ToString(TimestampFormat) + "')");
                    }
                }

                // Collect tags
                if (node.Tags != null && node.Tags.Count > 0)
                {
                    List<TagMetadata> tags = TagMetadata.FromNameValueCollection(
                        node.TenantGUID,
                        node.GraphGUID,
                        node.GUID,
                        null,
                        node.Tags);

                    foreach (TagMetadata tag in tags)
                    {
                        tagValues.Add(
                            "('" + tag.GUID + "', " +
                            "'" + node.TenantGUID + "', " +
                            "'" + node.GraphGUID + "', " +
                            "'" + node.GUID + "', " +
                            "NULL, " +
                            "'" + Sanitizer.Sanitize(tag.Key) + "', " +
                            "'" + Sanitizer.Sanitize(tag.Value) + "', " +
                            "'" + tag.CreatedUtc.ToString(TimestampFormat) + "', " +
                            "'" + tag.LastUpdateUtc.ToString(TimestampFormat) + "')");
                    }
                }

                // Collect vectors
                if (node.Vectors != null && node.Vectors.Count > 0)
                {
                    foreach (VectorMetadata vector in node.Vectors)
                    {
                        string vectorsString = "NULL";
                        if (vector.Vectors != null && vector.Vectors.Count > 0)
                        {
                            vectorsString = Converters.BytesToHex(Converters.VectorToBlob(vector.Vectors));
                        }

                        vectorValues.Add(
                            "('" + vector.GUID + "', " +
                            "'" + node.TenantGUID + "', " +
                            "'" + node.GraphGUID + "', " +
                            "'" + node.GUID + "', " +
                            "NULL, " +
                            "'" + Sanitizer.Sanitize(vector.Model) + "', " +
                            vector.Dimensionality + ", " +
                            "'" + Sanitizer.Sanitize(vector.Content) + "', " +
                            vectorsString + ", " +
                            "'" + vector.CreatedUtc.ToString(TimestampFormat) + "', " +
                            "'" + vector.LastUpdateUtc.ToString(TimestampFormat) + "')");
                    }
                }
            }

            // Build multi-row INSERT for nodes
            if (nodeValues.Count > 0)
            {
                ret.Append("INSERT INTO 'nodes' (guid, tenantguid, graphguid, name, data, createdutc, lastupdateutc) VALUES ");
                ret.Append(string.Join(", ", nodeValues));
                ret.Append("; ");
            }

            // Build multi-row INSERT for labels
            if (labelValues.Count > 0)
            {
                ret.Append("INSERT INTO 'labels' (guid, tenantguid, graphguid, nodeguid, edgeguid, label, createdutc, lastupdateutc) VALUES ");
                ret.Append(string.Join(", ", labelValues));
                ret.Append("; ");
            }

            // Build multi-row INSERT for tags
            if (tagValues.Count > 0)
            {
                ret.Append("INSERT INTO 'tags' (guid, tenantguid, graphguid, nodeguid, edgeguid, tagkey, tagvalue, createdutc, lastupdateutc) VALUES ");
                ret.Append(string.Join(", ", tagValues));
                ret.Append("; ");
            }

            // Build multi-row INSERT for vectors
            if (vectorValues.Count > 0)
            {
                ret.Append("INSERT INTO 'vectors' (guid, tenantguid, graphguid, nodeguid, edgeguid, model, dimensionality, content, embeddings, createdutc, lastupdateutc) VALUES ");
                ret.Append(string.Join(", ", vectorValues));
                ret.Append("; ");
            }

            return ret.ToString();
        }

        internal static string SelectAllInTenant(
            Guid tenantGuid,
            int batchSize = 100,
            int skip = 0,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            KeysetMarker marker = null)
        {
            string ret = "SELECT * FROM 'nodes' WHERE tenantguid = '" + tenantGuid + "' ";
            ret += KeysetOrdering.PageClause(order, "ORDER BY " + Converters.EnumerationOrderToClause(order) + " ", batchSize, skip, marker);
            return ret;
        }

        internal static string SelectAllInGraph(
            Guid tenantGuid,
            Guid graphGuid,
            int batchSize = 100,
            int skip = 0,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            KeysetMarker marker = null)
        {
            string ret =
                "SELECT * FROM 'nodes' WHERE tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' ";

            ret += KeysetOrdering.PageClause(order, "ORDER BY " + Converters.EnumerationOrderToClause(order) + " ", batchSize, skip, marker);
            return ret;
        }

        internal static string SelectMany(Guid tenantGuid, List<Guid> guids)
        {
            string ret = "SELECT * FROM 'nodes' WHERE tenantguid = '" + tenantGuid + "' AND guid IN (";

            for (int i = 0; i < guids.Count; i++)
            {
                if (i > 0) ret += ",";
                ret += "'" + Sanitizer.Sanitize(guids[i].ToString()) + "'";
            }

            ret += ");";
            return ret;
        }

        internal static string SelectMany(
            Guid tenantGuid,
            Guid graphGuid,
            string name,
            List<string> labels,
            NameValueCollection tags,
            Expr nodeFilter = null,
            int batchSize = 100,
            int skip = 0,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            DataQuery dataQuery = null)
        {
            string ret = "SELECT * FROM 'nodes' ";

            if (labels != null && labels.Count > 0)
                ret += "INNER JOIN 'labels' "
                    + "ON nodes.guid = labels.nodeguid "
                    + "AND nodes.graphguid = labels.graphguid "
                    + "AND nodes.tenantguid = labels.tenantguid ";

            if (tags != null && tags.Count > 0)
            {
                int added = 1;
                foreach (string key in tags.AllKeys)
                {
                    ret +=
                        "INNER JOIN 'tags' t" + added.ToString() + " " +
                        "ON nodes.guid = t" + added.ToString() + ".nodeguid " +
                        "AND nodes.graphguid = t" + added.ToString() + ".graphguid " +
                        "AND nodes.tenantguid = t" + added.ToString() + ".tenantguid ";
                    added++;
                }
            }

            ret += "WHERE "
                + "nodes.tenantguid = '" + tenantGuid + "' "
                + "AND nodes.graphguid = '" + graphGuid + "' ";

            if (!String.IsNullOrEmpty(name))
                ret += "AND nodes.name LIKE '%" + Sanitizer.Sanitize(name) + "%' ";

            if (labels != null && labels.Count > 0)
            {
                string labelList = "(";

                int labelsAdded = 0;
                foreach (string label in labels)
                {
                    if (labelsAdded > 0) labelList += ",";
                    labelList += "'" + Sanitizer.Sanitize(label) + "'";
                    labelsAdded++;
                }

                labelList += ")";

                ret += "AND labels.label IN " + labelList + " ";
            }

            if (tags != null && tags.Count > 0)
            {
                int added = 1;
                foreach (string key in tags.AllKeys)
                {
                    string val = tags.Get(key);
                    ret += "AND t" + added.ToString() + ".tagkey = '" + Sanitizer.Sanitize(key) + "' ";
                    if (!String.IsNullOrEmpty(val)) ret += "AND t" + added.ToString() + ".tagvalue = '" + Sanitizer.Sanitize(val) + "' ";
                    else ret += "AND t" + added.ToString() + ".tagvalue IS NULL ";
                    added++;
                }
            }

            if (nodeFilter != null)
            {
                string filterClause = Converters.ExpressionToWhereClause("nodes", nodeFilter);
                if (!String.IsNullOrEmpty(filterClause)) ret += "AND (" + filterClause + ") ";
            }

            if (dataQuery != null)
                ret += "AND " + Converters.DataQueryToWhereClause("nodes", dataQuery) + " ";

            if (labels != null && labels.Count > 0)
            {
                ret += "GROUP BY nodes.guid ";

                int labelsAdded = 0;
                ret += "HAVING ";
                foreach (string label in labels)
                {
                    if (labelsAdded > 0) ret += "AND ";
                    ret += "SUM(CASE WHEN labels.label = '" + Sanitizer.Sanitize(label) + "' THEN 1 ELSE 0 END) > 0 ";
                    labelsAdded++;
                }
            }

            ret +=
                "ORDER BY " + Converters.EnumerationOrderToClause(order) + " "
                + "LIMIT " + batchSize + " OFFSET " + skip + ";";

            return ret;
        }

        internal static string SelectByGuid(Guid tenantGuid, Guid guid)
        {
            return "SELECT * FROM 'nodes' WHERE "
                + "guid = '" + guid + "' "
                + "AND tenantguid = '" + tenantGuid + "';";
        }

        internal static string SelectByGuids(Guid tenantGuid, List<Guid> guids)
        {
            return
                "SELECT * FROM 'nodes' " +
                "WHERE tenantguid = '" + tenantGuid + "' " +
                "AND guid IN (" +
                string.Join(", ", guids.Select(g => "'" + g + "'")) +
                ");";
        }

        internal static string SelectMostConnected(
            Guid tenantGuid,
            Guid graphGuid,
            List<string> labels,
            NameValueCollection tags,
            Expr nodeFilter = null,
            int batchSize = 100,
            int skip = 0,
            DataQuery dataQuery = null)
        {
            string ret = 
                "WITH edge_counts AS ( " +
                "SELECT " +
                    "n.guid, " +
                    "(SELECT COUNT(*) FROM edges WHERE toguid = n.guid) AS edges_in, " +
                    "(SELECT COUNT(*) FROM edges WHERE fromguid = n.guid) AS edges_out " +
                "FROM nodes n " +
                "WHERE n.tenantguid = '" + tenantGuid + "' " +
                "AND n.graphguid = '" + graphGuid + "' " +
                ") ";

            ret += 
                "SELECT nodes.*, " +
                "COALESCE(edge_counts.edges_in, 0) AS edges_in, " +
                "COALESCE(edge_counts.edges_out, 0) AS edges_out, " +
                "COALESCE(edge_counts.edges_in, 0) + COALESCE(edge_counts.edges_out, 0) AS edges_total " +
                "FROM 'nodes' " +
                "LEFT JOIN edge_counts ON nodes.guid = edge_counts.guid ";

            if (labels != null && labels.Count > 0)
                ret += 
                    "INNER JOIN 'labels' " +
                    "ON nodes.guid = labels.nodeguid " +
                    "AND nodes.graphguid = labels.graphguid " +
                    "AND nodes.tenantguid = labels.tenantguid ";

            if (tags != null && tags.Count > 0)
            {
                int added = 1;
                foreach (string key in tags.AllKeys)
                {
                    ret +=
                        "INNER JOIN 'tags' t" + added.ToString() + " " +
                        "ON nodes.guid = t" + added.ToString() + ".nodeguid " +
                        "AND nodes.graphguid = t" + added.ToString() + ".graphguid " +
                        "AND nodes.tenantguid = t" + added.ToString() + ".tenantguid ";
                    added++;
                }
            }

            ret += 
                "WHERE " +
                "nodes.tenantguid = '" + tenantGuid + "' " +
                "AND nodes.graphguid = '" + graphGuid + "' ";

            if (labels != null && labels.Count > 0)
            {
                string labelList = "(";
                int labelsAdded = 0;
                foreach (string label in labels)
                {
                    if (labelsAdded > 0) labelList += ",";
                    labelList += "'" + Sanitizer.Sanitize(label) + "'";
                    labelsAdded++;
                }
                labelList += ")";
                ret += "AND labels.label IN " + labelList + " ";
            }

            if (tags != null && tags.Count > 0)
            {
                int added = 1;
                foreach (string key in tags.AllKeys)
                {
                    string val = tags.Get(key);
                    ret += "AND t" + added.ToString() + ".tagkey = '" + Sanitizer.Sanitize(key) + "' ";
                    if (!String.IsNullOrEmpty(val)) ret += "AND t" + added.ToString() + ".tagvalue = '" + Sanitizer.Sanitize(val) + "' ";
                    else ret += "AND t" + added.ToString() + ".tagvalue IS NULL ";
                    added++;
                }
            }

            if (nodeFilter != null)
            {
                string filterClause = Converters.ExpressionToWhereClause("nodes", nodeFilter);
                if (!String.IsNullOrEmpty(filterClause)) ret += "AND (" + filterClause + ") ";
            }

            if (dataQuery != null)
                ret += "AND " + Converters.DataQueryToWhereClause("nodes", dataQuery) + " ";

            if (labels != null && labels.Count > 0)
            {
                ret += "GROUP BY nodes.guid ";
                int labelsAdded = 0;
                ret += "HAVING ";
                foreach (string label in labels)
                {
                    if (labelsAdded > 0) ret += "AND ";
                    ret += "SUM(CASE WHEN labels.label = '" + Sanitizer.Sanitize(label) + "' THEN 1 ELSE 0 END) > 0 ";
                    labelsAdded++;
                }
            }

            ret += "ORDER BY edges_total DESC, nodes.guid DESC ";
            ret += "LIMIT " + batchSize + " OFFSET " + skip + ";";

            return ret;
        }

        internal static string SelectLeastConnected(
            Guid tenantGuid,
            Guid graphGuid,
            List<string> labels,
            NameValueCollection tags,
            Expr nodeFilter = null,
            int batchSize = 100,
            int skip = 0,
            DataQuery dataQuery = null)
        {
            string ret =
                "WITH edge_counts AS ( " +
                "SELECT " +
                    "n.guid, " +
                    "(SELECT COUNT(*) FROM edges WHERE toguid = n.guid) AS edges_in, " +
                    "(SELECT COUNT(*) FROM edges WHERE fromguid = n.guid) AS edges_out " +
                "FROM nodes n " +
                "WHERE n.tenantguid = '" + tenantGuid + "' " +
                "AND n.graphguid = '" + graphGuid + "' " +
                ") ";

            ret +=
                "SELECT nodes.*, " +
                "COALESCE(edge_counts.edges_in, 0) AS edges_in, " +
                "COALESCE(edge_counts.edges_out, 0) AS edges_out, " +
                "COALESCE(edge_counts.edges_in, 0) + COALESCE(edge_counts.edges_out, 0) AS edges_total " +
                "FROM 'nodes' " +
                "LEFT JOIN edge_counts ON nodes.guid = edge_counts.guid ";

            if (labels != null && labels.Count > 0)
                ret +=
                    "INNER JOIN 'labels' " +
                    "ON nodes.guid = labels.nodeguid " +
                    "AND nodes.graphguid = labels.graphguid " +
                    "AND nodes.tenantguid = labels.tenantguid ";

            if (tags != null && tags.Count > 0)
            {
                int added = 1;
                foreach (string key in tags.AllKeys)
                {
                    ret +=
                        "INNER JOIN 'tags' t" + added.ToString() + " " +
                        "ON nodes.guid = t" + added.ToString() + ".nodeguid " +
                        "AND nodes.graphguid = t" + added.ToString() + ".graphguid " +
                        "AND nodes.tenantguid = t" + added.ToString() + ".tenantguid ";
                    added++;
                }
            }

            ret +=
                "WHERE " +
                "nodes.tenantguid = '" + tenantGuid + "' " +
                "AND nodes.graphguid = '" + graphGuid + "' ";

            if (labels != null && labels.Count > 0)
            {
                string labelList = "(";
                int labelsAdded = 0;
                foreach (string label in labels)
                {
                    if (labelsAdded > 0) labelList += ",";
                    labelList += "'" + Sanitizer.Sanitize(label) + "'";
                    labelsAdded++;
                }
                labelList += ")";
                ret += "AND labels.label IN " + labelList + " ";
            }

            if (tags != null && tags.Count > 0)
            {
                int added = 1;
                foreach (string key in tags.AllKeys)
                {
                    string val = tags.Get(key);
                    ret += "AND t" + added.ToString() + ".tagkey = '" + Sanitizer.Sanitize(key) + "' ";
                    if (!String.IsNullOrEmpty(val)) ret += "AND t" + added.ToString() + ".tagvalue = '" + Sanitizer.Sanitize(val) + "' ";
                    else ret += "AND t" + added.ToString() + ".tagvalue IS NULL ";
                    added++;
                }
            }

            if (nodeFilter != null)
            {
                string filterClause = Converters.ExpressionToWhereClause("nodes", nodeFilter);
                if (!String.IsNullOrEmpty(filterClause)) ret += "AND (" + filterClause + ") ";
            }

            if (dataQuery != null)
                ret += "AND " + Converters.DataQueryToWhereClause("nodes", dataQuery) + " ";

            if (labels != null && labels.Count > 0)
            {
                ret += "GROUP BY nodes.guid ";
                int labelsAdded = 0;
                ret += "HAVING ";
                foreach (string label in labels)
                {
                    if (labelsAdded > 0) ret += "AND ";
                    ret += "SUM(CASE WHEN labels.label = '" + Sanitizer.Sanitize(label) + "' THEN 1 ELSE 0 END) > 0 ";
                    labelsAdded++;
                }
            }

            ret += "ORDER BY edges_total ASC, nodes.guid ASC ";
            ret += "LIMIT " + batchSize + " OFFSET " + skip + ";";

            return ret;
        }

        internal static string GetRecordPage(
            Guid? tenantGuid,
            Guid? graphGuid,
            List<string> labels,
            NameValueCollection tags,
            Expr nodeFilter = null,
            int batchSize = 100,
            int skip = 0,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            Node marker = null,
            DataQuery dataQuery = null)
        {
            string ret = "SELECT nodes.* FROM 'nodes' ";

            if (tags != null && tags.Count > 0)
            {
                int added = 1;
                foreach (string key in tags.AllKeys)
                {
                    ret +=
                        "INNER JOIN 'tags' t" + added.ToString() + " " +
                        "ON nodes.guid = t" + added.ToString() + ".nodeguid " +
                        "AND nodes.graphguid = t" + added.ToString() + ".graphguid " +
                        "AND nodes.tenantguid = t" + added.ToString() + ".tenantguid ";
                    added++;
                }
            }

            ret += "WHERE nodes.guid IS NOT NULL ";

            if (tenantGuid != null)
                ret += "AND nodes.tenantguid = '" + tenantGuid.Value.ToString() + "' ";

            if (graphGuid != null)
                ret += "AND nodes.graphguid = '" + graphGuid.Value.ToString() + "' ";

            if (labels != null && labels.Count > 0)
            {
                foreach (string label in labels)
                {
                    ret += "AND EXISTS (SELECT 1 FROM 'labels' " +
                           "WHERE labels.nodeguid = nodes.guid " +
                           "AND labels.graphguid = nodes.graphguid " +
                           "AND labels.tenantguid = nodes.tenantguid " +
                           "AND labels.label = '" + Sanitizer.Sanitize(label) + "') ";
                }
            }

            if (tags != null && tags.Count > 0)
            {
                int added = 1;
                foreach (string key in tags.AllKeys)
                {
                    string val = tags.Get(key);
                    ret += "AND t" + added.ToString() + ".tagkey = '" + Sanitizer.Sanitize(key) + "' ";
                    if (!String.IsNullOrEmpty(val))
                        ret += "AND t" + added.ToString() + ".tagvalue = '" + Sanitizer.Sanitize(val) + "' ";
                    else
                        ret += "AND t" + added.ToString() + ".tagvalue IS NULL ";
                    added++;
                }
            }

            if (nodeFilter != null)
            {
                string filterClause = Converters.ExpressionToWhereClause("nodes", nodeFilter);
                if (!String.IsNullOrEmpty(filterClause))
                    ret += "AND (" + filterClause + ") ";
            }

            if (dataQuery != null)
                ret += "AND " + Converters.DataQueryToWhereClause("nodes", dataQuery) + " ";

            if (marker != null)
            {
                ret += "AND " + MarkerWhereClause(order, marker) + " ";
            }

            ret += OrderByClause(order);
            ret += "LIMIT " + batchSize;
            if (marker == null && skip > 0) ret += " OFFSET " + skip;
            ret += ";";

            return ret;
        }

        internal static string GetRecordCount(
            Guid? tenantGuid,
            Guid? graphGuid,
            List<string> labels,
            NameValueCollection tags,
            Expr nodeFilter = null,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            Node marker = null,
            DataQuery dataQuery = null)
        {
            bool needsDistinct = (tags != null && tags.Count > 0);
            string ret = needsDistinct
                ? "SELECT COUNT(DISTINCT nodes.guid) AS record_count FROM 'nodes' "
                : "SELECT COUNT(*) AS record_count FROM 'nodes' ";

            if (tags != null && tags.Count > 0)
            {
                int added = 1;
                foreach (string key in tags.AllKeys)
                {
                    ret +=
                        "INNER JOIN 'tags' t" + added.ToString() + " " +
                        "ON nodes.guid = t" + added.ToString() + ".nodeguid " +
                        "AND nodes.graphguid = t" + added.ToString() + ".graphguid " +
                        "AND nodes.tenantguid = t" + added.ToString() + ".tenantguid ";
                    added++;
                }
            }

            ret += "WHERE nodes.guid IS NOT NULL ";

            if (tenantGuid != null)
                ret += "AND nodes.tenantguid = '" + tenantGuid.Value.ToString() + "' ";

            if (graphGuid != null)
                ret += "AND nodes.graphguid = '" + graphGuid.Value.ToString() + "' ";

            if (labels != null && labels.Count > 0)
            {
                foreach (string label in labels)
                {
                    ret += "AND EXISTS (SELECT 1 FROM 'labels' " +
                           "WHERE labels.nodeguid = nodes.guid " +
                           "AND labels.graphguid = nodes.graphguid " +
                           "AND labels.tenantguid = nodes.tenantguid " +
                           "AND labels.label = '" + Sanitizer.Sanitize(label) + "') ";
                }
            }

            if (tags != null && tags.Count > 0)
            {
                int added = 1;
                foreach (string key in tags.AllKeys)
                {
                    string val = tags.Get(key);
                    ret += "AND t" + added.ToString() + ".tagkey = '" + Sanitizer.Sanitize(key) + "' ";
                    if (!String.IsNullOrEmpty(val))
                        ret += "AND t" + added.ToString() + ".tagvalue = '" + Sanitizer.Sanitize(val) + "' ";
                    else
                        ret += "AND t" + added.ToString() + ".tagvalue IS NULL ";
                    added++;
                }
            }

            if (nodeFilter != null)
            {
                string filterClause = Converters.ExpressionToWhereClause("nodes", nodeFilter);
                if (!String.IsNullOrEmpty(filterClause))
                    ret += "AND (" + filterClause + ") ";
            }

            if (dataQuery != null)
                ret += "AND " + Converters.DataQueryToWhereClause("nodes", dataQuery) + " ";

            if (marker != null)
            {
                ret += "AND " + MarkerWhereClause(order, marker) + " ";
            }

            ret += ";";

            return ret;
        }

        internal static string Update(Node node)
        {
            if (node == null) throw new ArgumentNullException(nameof(node));

            string ret = string.Empty;

            string data = null;
            if (node.Data != null) data = Sanitizer.SanitizeJson(Serializer.SerializeJson(node.Data, false));

            ret +=
                "UPDATE 'nodes' SET " +
                "name = '" + Sanitizer.Sanitize(node.Name) + "', " +
                "data = " + (!String.IsNullOrEmpty(data) ? "'" + data + "', " : "NULL, ") +
                "lastupdateutc = '" + DateTime.UtcNow.ToString(TimestampFormat) + "' " +
                "WHERE tenantguid = '" + node.TenantGUID + "' " +
                "AND graphguid = '" + node.GraphGUID + "' " +
                "AND guid = '" + node.GUID + "'; ";

            ret +=
                "DELETE FROM 'labels' WHERE " +
                "tenantguid = '" + node.TenantGUID + "' " +
                "AND graphguid = '" + node.GraphGUID + "' " +
                "AND nodeguid = '" + node.GUID + "'; ";

            ret +=
                "DELETE FROM 'tags' WHERE " +
                "tenantguid = '" + node.TenantGUID + "' " +
                "AND graphguid = '" + node.GraphGUID + "' " +
                "AND nodeguid = '" + node.GUID + "'; ";

            ret +=
                "DELETE FROM 'vectors' WHERE " +
                "tenantguid = '" + node.TenantGUID + "' " +
                "AND graphguid = '" + node.GraphGUID + "' " +
                "AND nodeguid = '" + node.GUID + "'; ";

            if (node.Labels != null && node.Labels.Count > 0)
            {
                List<LabelMetadata> labels = LabelMetadata.FromListString(
                    node.TenantGUID,
                    node.GraphGUID,
                    node.GUID,
                    null,
                    node.Labels);

                foreach (LabelMetadata label in labels)
                {
                    ret +=
                        "INSERT INTO 'labels' " +
                        "(guid, tenantguid, graphguid, nodeguid, edgeguid, label, createdutc, lastupdateutc) VALUES " +
                        "('" + label.GUID + "', " +
                        "'" + node.TenantGUID + "', " +
                        "'" + node.GraphGUID + "', " +
                        "'" + node.GUID + "', " +
                        (label.EdgeGUID.HasValue ? "'" + label.EdgeGUID + "'" : "NULL") + ", " +
                        "'" + Sanitizer.Sanitize(label.Label) + "', " +
                        "'" + label.CreatedUtc.ToString(TimestampFormat) + "', " +
                        "'" + DateTime.UtcNow.ToString(TimestampFormat) + "'); ";
                }
            }

            if (node.Tags != null && node.Tags.Count > 0)
            {
                List<TagMetadata> tags = TagMetadata.FromNameValueCollection(
                    node.TenantGUID,
                    node.GraphGUID,
                    node.GUID,
                    null,
                    node.Tags);

                foreach (TagMetadata tag in tags)
                {
                    ret +=
                        "INSERT INTO 'tags' " +
                        "(guid, tenantguid, graphguid, nodeguid, edgeguid, tagkey, tagvalue, createdutc, lastupdateutc) VALUES " +
                        "('" + tag.GUID + "', " +
                        "'" + node.TenantGUID + "', " +
                        "'" + node.GraphGUID + "', " +
                        "'" + node.GUID + "', " +
                        (tag.EdgeGUID.HasValue ? "'" + tag.EdgeGUID + "'" : "NULL") + ", " +
                        "'" + Sanitizer.Sanitize(tag.Key) + "', " +
                        "'" + Sanitizer.Sanitize(tag.Value) + "', " +
                        "'" + tag.CreatedUtc.ToString(TimestampFormat) + "', " +
                        "'" + DateTime.UtcNow.ToString(TimestampFormat) + "'); ";
                }
            }

            if (node.Vectors != null && node.Vectors.Count > 0)
            {
                foreach (VectorMetadata vector in node.Vectors)
                {
                    string vectorsString = string.Empty;
                    if (vector.Vectors != null && vector.Vectors.Count > 0)
                    {
                        vectorsString = Converters.BytesToHex(Converters.VectorToBlob(vector.Vectors));
                    }

                    ret +=
                        "INSERT INTO 'vectors' " +
                        "(guid, tenantguid, graphguid, nodeguid, edgeguid, model, dimensionality, content, embeddings, createdutc, lastupdateutc) VALUES " +
                        "('" + vector.GUID + "', " +
                        "'" + node.TenantGUID + "', " +
                        "'" + node.GraphGUID + "', " +
                        "'" + node.GUID + "', " +
                        (vector.EdgeGUID.HasValue ? "'" + vector.EdgeGUID + "'" : "NULL") + ", " +
                        "'" + Sanitizer.Sanitize(vector.Model) + "', " +
                        vector.Dimensionality + ", " +
                        "'" + Sanitizer.Sanitize(vector.Content) + "', " +
                        vectorsString + ", " +
                        "'" + vector.CreatedUtc.ToString(TimestampFormat) + "', " +
                        "'" + DateTime.UtcNow.ToString(TimestampFormat) + "'); ";
                }
            }

            ret +=
                "SELECT * FROM 'nodes' WHERE "
                + "guid = '" + node.GUID + "' "
                + "AND tenantguid = '" + node.TenantGUID + "' "
                + "AND graphguid = '" + node.GraphGUID + "';";

            return ret;
        }

        internal static string Delete(Guid tenantGuid, Guid graphGuid, Guid nodeGuid)
        {
            string ret = string.Empty;

            // First delete associated edges and their related data
            ret +=
                // Find and delete all edge metadata related to this node
                "DELETE FROM 'labels' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND edgeguid IN (SELECT guid FROM 'edges' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND (fromguid = '" + nodeGuid + "' OR toguid = '" + nodeGuid + "')); ";

            ret +=
                "DELETE FROM 'tags' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND edgeguid IN (SELECT guid FROM 'edges' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND (fromguid = '" + nodeGuid + "' OR toguid = '" + nodeGuid + "')); ";

            ret +=
                "DELETE FROM 'vectors' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND edgeguid IN (SELECT guid FROM 'edges' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND (fromguid = '" + nodeGuid + "' OR toguid = '" + nodeGuid + "')); ";

            // Delete the edges themselves
            ret +=
                "DELETE FROM 'edges' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND (fromguid = '" + nodeGuid + "' OR toguid = '" + nodeGuid + "'); ";

            // Now delete the node's own metadata
            ret +=
                "DELETE FROM 'labels' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND nodeguid = '" + nodeGuid + "'; ";

            ret +=
                "DELETE FROM 'tags' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND nodeguid = '" + nodeGuid + "'; ";

            ret +=
                "DELETE FROM 'vectors' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND nodeguid = '" + nodeGuid + "'; ";

            // Finally delete the node itself
            ret +=
                "DELETE FROM 'nodes' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND guid = '" + nodeGuid + "'; ";

            return ret;
        }

        internal static string DeleteAllInTenant(Guid tenantGuid)
        {
            string ret = string.Empty;

            // Delete all edge metadata
            ret += "DELETE FROM 'labels' WHERE tenantguid = '" + tenantGuid + "' AND edgeguid IS NOT NULL; ";
            ret += "DELETE FROM 'tags' WHERE tenantguid = '" + tenantGuid + "' AND edgeguid IS NOT NULL; ";
            ret += "DELETE FROM 'vectors' WHERE tenantguid = '" + tenantGuid + "' AND edgeguid IS NOT NULL; ";

            // Delete all edges
            ret += "DELETE FROM 'edges' WHERE tenantguid = '" + tenantGuid + "'; ";

            // Delete all node metadata
            ret += "DELETE FROM 'labels' WHERE tenantguid = '" + tenantGuid + "' AND nodeguid IS NOT NULL; ";
            ret += "DELETE FROM 'tags' WHERE tenantguid = '" + tenantGuid + "' AND nodeguid IS NOT NULL; ";
            ret += "DELETE FROM 'vectors' WHERE tenantguid = '" + tenantGuid + "' AND nodeguid IS NOT NULL; ";

            // Delete all nodes
            ret += "DELETE FROM 'nodes' WHERE tenantguid = '" + tenantGuid + "'; ";

            return ret;
        }

        internal static string DeleteAllInGraph(Guid tenantGuid, Guid graphGuid)
        {
            string ret = string.Empty;

            // Delete all edge metadata
            ret +=
                "DELETE FROM 'labels' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND edgeguid IS NOT NULL; ";

            ret +=
                "DELETE FROM 'tags' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND edgeguid IS NOT NULL; ";

            ret +=
                "DELETE FROM 'vectors' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND edgeguid IS NOT NULL; ";

            // Delete all edges
            ret +=
                "DELETE FROM 'edges' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "'; ";

            // Delete all node metadata
            ret +=
                "DELETE FROM 'labels' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND nodeguid IS NOT NULL; ";

            ret +=
                "DELETE FROM 'tags' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND nodeguid IS NOT NULL; ";

            ret +=
                "DELETE FROM 'vectors' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND nodeguid IS NOT NULL; ";

            // Delete all nodes
            ret +=
                "DELETE FROM 'nodes' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "'; ";

            return ret;
        }

        internal static string DeleteMany(Guid tenantGuid, Guid graphGuid, List<Guid> nodeGuids)
        {
            if (nodeGuids == null || nodeGuids.Count == 0) return string.Empty;

            string guidList = string.Join(",", nodeGuids.Select(guid => "'" + guid + "'"));

            string ret = string.Empty;

            // Delete associated edges and their metadata
            ret +=
                // Delete edge labels
                "DELETE FROM 'labels' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND edgeguid IN (SELECT guid FROM 'edges' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND (fromguid IN (" + guidList + ") OR toguid IN (" + guidList + "))); ";

            ret +=
                // Delete edge tags
                "DELETE FROM 'tags' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND edgeguid IN (SELECT guid FROM 'edges' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND (fromguid IN (" + guidList + ") OR toguid IN (" + guidList + "))); ";

            ret +=
                // Delete edge vectors
                "DELETE FROM 'vectors' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND edgeguid IN (SELECT guid FROM 'edges' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND (fromguid IN (" + guidList + ") OR toguid IN (" + guidList + "))); ";

            // Delete the edges
            ret +=
                "DELETE FROM 'edges' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND (fromguid IN (" + guidList + ") OR toguid IN (" + guidList + ")); ";

            // Now delete the node metadata
            ret +=
                "DELETE FROM 'labels' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND nodeguid IN (" + guidList + "); ";

            ret +=
                "DELETE FROM 'tags' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND nodeguid IN (" + guidList + "); ";

            ret +=
                "DELETE FROM 'vectors' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND nodeguid IN (" + guidList + "); ";

            // Finally delete the nodes
            ret +=
                "DELETE FROM 'nodes' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND guid IN (" + guidList + "); ";

            return ret;
        }

        internal static string BatchExists(Guid tenantGuid, Guid graphGuid, List<Guid> nodeGuids)
        {
            if (nodeGuids == null || nodeGuids.Count < 1)
            {
                return "SELECT CAST(NULL AS TEXT) AS guid, CAST(0 AS INT) AS \"exists\" WHERE 1 = 0;";
            }

            string query = "WITH temp(guid) AS (VALUES ";

            for (int i = 0; i < nodeGuids.Count; i++)
            {
                if (i > 0) query += ",";
                query += "('" + nodeGuids[i].ToString() + "')";
            }

            query +=
                ") "
                + "SELECT temp.guid, CASE WHEN nodes.guid IS NOT NULL THEN 1 ELSE 0 END as \"exists\" "
                + "FROM temp "
                + "LEFT JOIN nodes ON temp.guid = nodes.guid "
                + "AND nodes.graphguid = '" + graphGuid + "' "
                + "AND nodes.tenantguid = '" + tenantGuid + "';";

            return query;
        }

        private static string OrderByClause(EnumerationOrderEnum order)
        {
            switch (order)
            {
                case EnumerationOrderEnum.CreatedAscending:
                    return KeysetOrdering.OrderBy(false, "nodes.createdutc", "nodes.guid");
                case EnumerationOrderEnum.GuidAscending:
                    return KeysetOrdering.OrderBy(false, "nodes.guid");
                case EnumerationOrderEnum.GuidDescending:
                    return KeysetOrdering.OrderBy(true, "nodes.guid");
                case EnumerationOrderEnum.NameAscending:
                    return KeysetOrdering.OrderBy(false, "nodes.name", "nodes.guid");
                case EnumerationOrderEnum.NameDescending:
                    return KeysetOrdering.OrderBy(true, "nodes.name", "nodes.guid");
                default:
                    return KeysetOrdering.OrderBy(true, "nodes.createdutc", "nodes.guid");
            }
        }

        private static string MarkerWhereClause(EnumerationOrderEnum order, Node marker)
        {
            switch (order)
            {
                case EnumerationOrderEnum.CreatedAscending:
                    return KeysetOrdering.After(false, new string[] { "nodes.createdutc", "nodes.guid" }, new string[] { "'" + marker.CreatedUtc.ToString(TimestampFormat) + "'", "'" + marker.GUID + "'" });
                case EnumerationOrderEnum.GuidAscending:
                    return KeysetOrdering.After(false, new string[] { "nodes.guid" }, new string[] { "'" + marker.GUID + "'" });
                case EnumerationOrderEnum.GuidDescending:
                    return KeysetOrdering.After(true, new string[] { "nodes.guid" }, new string[] { "'" + marker.GUID + "'" });
                case EnumerationOrderEnum.NameAscending:
                    return KeysetOrdering.After(false, new string[] { "nodes.name", "nodes.guid" }, new string[] { "'" + Sanitizer.Sanitize(marker.Name) + "'", "'" + marker.GUID + "'" });
                case EnumerationOrderEnum.NameDescending:
                    return KeysetOrdering.After(true, new string[] { "nodes.name", "nodes.guid" }, new string[] { "'" + Sanitizer.Sanitize(marker.Name) + "'", "'" + marker.GUID + "'" });
                default:
                    return KeysetOrdering.After(true, new string[] { "nodes.createdutc", "nodes.guid" }, new string[] { "'" + marker.CreatedUtc.ToString(TimestampFormat) + "'", "'" + marker.GUID + "'" });
            }
        }
    }
}


