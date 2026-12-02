namespace LiteGraph.GraphRepositories.Postgresql.Queries
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Specialized;
    using System.Linq;
    using System.Reflection.Emit;
    using System.Text;
    using System.Threading.Tasks;
    using ExpressionTree;
    using LiteGraph.Serialization;

    internal static class GraphQueries
    {
        internal static string TimestampFormat = "yyyy-MM-dd HH:mm:ss.ffffff";

        internal static Serializer Serializer = new Serializer();

        internal static string Insert(Graph graph)
        {
            if (graph == null) throw new ArgumentNullException(nameof(graph));

            string ret = string.Empty;

            ret +=
                "INSERT INTO 'graphs' "
                + "(guid, tenantguid, name, vectorindextype, vectorindexfile, vectorindexthreshold, "
                + "vectordimensionality, vectorindexm, vectorindexef, vectorindexefconstruction, "
                + "vectorindexdirty, vectorindexdirtyutc, vectorindexdirtyreason, "
                + "data, createdutc, lastupdateutc) VALUES "
                + "('" + graph.GUID + "',"
                + "'" + graph.TenantGUID + "',"
                + "'" + Sanitizer.Sanitize(graph.Name) + "',";

            // Vector index fields
            if (graph.VectorIndexType.HasValue) ret += "'" + graph.VectorIndexType.Value.ToString() + "',";
            else ret += "null,";

            if (!string.IsNullOrEmpty(graph.VectorIndexFile)) ret += "'" + Sanitizer.Sanitize(graph.VectorIndexFile) + "',";
            else ret += "null,";

            if (graph.VectorIndexThreshold.HasValue) ret += graph.VectorIndexThreshold.Value + ",";
            else ret += "null,";

            if (graph.VectorDimensionality.HasValue) ret += graph.VectorDimensionality.Value + ",";
            else ret += "null,";

            if (graph.VectorIndexM.HasValue) ret += graph.VectorIndexM.Value + ",";
            else ret += "null,";

            if (graph.VectorIndexEf.HasValue) ret += graph.VectorIndexEf.Value + ",";
            else ret += "null,";

            if (graph.VectorIndexEfConstruction.HasValue) ret += graph.VectorIndexEfConstruction.Value + ",";
            else ret += "null,";

            ret += graph.VectorIndexDirty ? "1," : "0,";

            if (graph.VectorIndexDirtyUtc.HasValue) ret += "'" + graph.VectorIndexDirtyUtc.Value.ToString(TimestampFormat) + "',";
            else ret += "null,";

            if (!string.IsNullOrEmpty(graph.VectorIndexDirtyReason)) ret += "'" + Sanitizer.Sanitize(graph.VectorIndexDirtyReason) + "',";
            else ret += "null,";

            if (graph.Data == null) ret += "null,";
            else ret += "'" + Sanitizer.SanitizeJson(Serializer.SerializeJson(graph.Data, false)) + "',";

            ret +=
                "'" + graph.CreatedUtc.ToString(TimestampFormat) + "',"
                + "'" + graph.LastUpdateUtc.ToString(TimestampFormat) + "'"
                + "); ";

            if (graph.Labels != null && graph.Labels.Count > 0)
            {
                List<LabelMetadata> labels = LabelMetadata.FromListString(
                    graph.TenantGUID,
                    graph.GUID,
                    null,
                    null,
                    graph.Labels);

                foreach (LabelMetadata label in labels)
                {
                    ret +=
                        "INSERT INTO 'labels' " +
                        "(guid, tenantguid, graphguid, nodeguid, edgeguid, label, createdutc, lastupdateutc) VALUES " +
                        "('" + label.GUID + "', " +
                        "'" + graph.TenantGUID + "', " +
                        "'" + graph.GUID + "', " +
                        "NULL, " +
                        "NULL, " +
                        "'" + Sanitizer.Sanitize(label.Label) + "', " +
                        "'" + label.CreatedUtc.ToString(TimestampFormat) + "', " +
                        "'" + label.LastUpdateUtc.ToString(TimestampFormat) + "'); ";
                }
            }

            if (graph.Tags != null && graph.Tags.Count > 0)
            {
                List<TagMetadata> tags = TagMetadata.FromNameValueCollection(
                    graph.TenantGUID,
                    graph.GUID,
                    null,
                    null,
                    graph.Tags);

                foreach (TagMetadata tag in tags)
                {
                    ret +=
                        "INSERT INTO 'tags' " +
                        "(guid, tenantguid, graphguid, nodeguid, edgeguid, tagkey, tagvalue, createdutc, lastupdateutc) VALUES " +
                        "('" + tag.GUID + "', " +
                        "'" + graph.TenantGUID + "', " +
                        "'" + graph.GUID + "', " +
                        "NULL, " +
                        "NULL, " +
                        "'" + Sanitizer.Sanitize(tag.Key) + "', " +
                        "'" + Sanitizer.Sanitize(tag.Value) + "', " +
                        "'" + tag.CreatedUtc.ToString(TimestampFormat) + "', " +
                        "'" + tag.LastUpdateUtc.ToString(TimestampFormat) + "'); ";
                }
            }

            if (graph.Vectors != null && graph.Vectors.Count > 0)
            {
                foreach (VectorMetadata vector in graph.Vectors)
                {
                    string vectorsString = string.Empty;
                    if (vector.Vectors != null && vector.Vectors.Count > 0)
                    {
                        vectorsString = Converters.VectorToSqlLiteral(vector.Vectors);
                    }

                    ret +=
                        "INSERT INTO 'vectors' " +
                        "(guid, tenantguid, graphguid, nodeguid, edgeguid, model, dimensionality, content, embeddings, createdutc, lastupdateutc) VALUES " +
                        "('" + vector.GUID + "', " +
                        "'" + graph.TenantGUID + "', " +
                        "'" + graph.GUID + "', " +
                        "NULL, " +
                        "NULL, " +
                        "'" + Sanitizer.Sanitize(vector.Model) + "', " +
                        vector.Dimensionality + ", " +
                        "'" + Sanitizer.Sanitize(vector.Content) + "', " +
                        vectorsString + ", " +
                        "'" + vector.CreatedUtc.ToString(TimestampFormat) + "', " +
                        "'" + vector.LastUpdateUtc.ToString(TimestampFormat) + "'); ";
                }
            }

            ret += "SELECT * FROM 'graphs' WHERE guid = '" + graph.GUID + "' AND tenantguid = '" + graph.TenantGUID + "';";
            return ret;
        }

        internal static string SelectAllInTenant(
            Guid tenantGuid,
            int batchSize = 100,
            int skip = 0,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            KeysetMarker marker = null)
        {
            string ret = "SELECT * FROM 'graphs' WHERE tenantguid = '" + tenantGuid + "' ";
            ret += KeysetOrdering.PageClause(order, OrderByClause(order), batchSize, skip, marker);
            return ret;
        }

        internal static string SelectByGuid(Guid tenantGuid, Guid guid)
        {
            return "SELECT * FROM 'graphs' WHERE tenantguid = '" + tenantGuid + "' AND guid = '" + guid + "';";
        }

        internal static string SelectByGuids(Guid tenantGuid, List<Guid> guids)
        {
            return
                "SELECT * FROM 'graphs' " +
                "WHERE tenantguid = '" + tenantGuid + "' " +
                "AND guid IN (" +
                string.Join(", ", guids.Select(g => "'" + g + "'")) +
                ");";
        }

        internal static string SelectMany(
            Guid tenantGuid,
            string name,
            List<string> labels,
            NameValueCollection tags,
            Expr graphFilter = null,
            int batchSize = 100,
            int skip = 0,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            DataQuery dataQuery = null)
        {
            string ret = "SELECT graphs.* FROM 'graphs' ";

            if (labels != null && labels.Count > 0)
                ret += "INNER JOIN 'labels' "
                    + "ON graphs.guid = labels.graphguid "
                    + "AND graphs.tenantguid = labels.tenantguid "
                    + "AND labels.nodeguid IS NULL "
                    + "AND labels.edgeguid IS NULL ";

            if (tags != null && tags.Count > 0)
            {
                int added = 1;
                foreach (string key in tags.AllKeys)
                {
                    ret +=
                        "INNER JOIN 'tags' t" + added.ToString() + " " +
                        "ON graphs.guid = t" + added.ToString() + ".graphguid " +
                        "AND graphs.tenantguid = t" + added.ToString() + ".tenantguid " +
                        "AND t" + added.ToString() + ".nodeguid IS NULL " +
                        "AND t" + added.ToString() + ".edgeguid IS NULL ";
                    added++;
                }
            }

            ret += "WHERE graphs.tenantguid = '" + tenantGuid + "' ";

            if (!String.IsNullOrEmpty(name))
                ret += "AND graphs.name LIKE '%" + Sanitizer.Sanitize(name) + "%' ";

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

            if (graphFilter != null)
            {
                string filterClause = Converters.ExpressionToWhereClause("graphs", graphFilter);
                if (!String.IsNullOrEmpty(filterClause)) ret += "AND (" + filterClause + ") ";
            }

            if (dataQuery != null)
                ret += "AND " + Converters.DataQueryToWhereClause("graphs", dataQuery) + " ";

            if (labels != null && labels.Count > 0)
            {
                ret += "GROUP BY graphs.guid ";

                int labelsAdded = 0;
                ret += "HAVING ";
                foreach (string label in labels)
                {
                    if (labelsAdded > 0) ret += "AND ";
                    ret += "SUM(CASE WHEN labels.label = '" + Sanitizer.Sanitize(label) + "' THEN 1 ELSE 0 END) > 0 ";
                    labelsAdded++;
                }
            }

            ret += OrderByClause(order);
            ret += "LIMIT " + batchSize + " OFFSET " + skip + ";";

            return ret;
        }

        internal static string GetRecordPage(
            Guid? tenantGuid,
            List<string> labels,
            NameValueCollection tags,
            Expr graphFilter = null,
            int batchSize = 100,
            int skip = 0,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            Graph marker = null,
            DataQuery dataQuery = null)
        {
            string ret = "SELECT graphs.* FROM 'graphs' WHERE graphs.guid IS NOT NULL ";

            if (tenantGuid != null)
                ret += "AND graphs.tenantguid = '" + tenantGuid.Value.ToString() + "' ";

            // Handle labels
            if (labels != null && labels.Count > 0)
            {
                foreach (string label in labels)
                {
                    ret += "AND EXISTS (SELECT 1 FROM 'labels' " +
                           "WHERE labels.graphguid = graphs.guid " +
                           "AND labels.tenantguid = graphs.tenantguid " +
                           "AND labels.nodeguid IS NULL " +
                           "AND labels.edgeguid IS NULL " +
                           "AND labels.label = '" + Sanitizer.Sanitize(label) + "') ";
                }
            }

            // Handle tags
            if (tags != null && tags.Count > 0)
            {
                foreach (string key in tags.AllKeys)
                {
                    string val = tags.Get(key);
                    ret += "AND EXISTS (SELECT 1 FROM 'tags' " +
                           "WHERE tags.graphguid = graphs.guid " +
                           "AND tags.tenantguid = graphs.tenantguid " +
                           "AND tags.nodeguid IS NULL " +
                           "AND tags.edgeguid IS NULL " +
                           "AND tags.tagkey = '" + Sanitizer.Sanitize(key) + "' ";

                    if (!String.IsNullOrEmpty(val))
                        ret += "AND tags.tagvalue = '" + Sanitizer.Sanitize(val) + "' ";
                    else
                        ret += "AND tags.tagvalue IS NULL ";

                    ret += ") ";
                }
            }

            if (graphFilter != null)
            {
                string filterClause = Converters.ExpressionToWhereClause("graphs", graphFilter);
                if (!String.IsNullOrEmpty(filterClause))
                    ret += "AND (" + filterClause + ") ";
            }

            if (dataQuery != null)
                ret += "AND " + Converters.DataQueryToWhereClause("graphs", dataQuery) + " ";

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
            List<string> labels,
            NameValueCollection tags,
            Expr graphFilter = null,
            EnumerationOrderEnum order = EnumerationOrderEnum.CreatedDescending,
            Graph marker = null,
            DataQuery dataQuery = null)
        {
            bool needsDistinct = (tags != null && tags.Count > 0);
            string ret = needsDistinct
                ? "SELECT COUNT(DISTINCT graphs.guid) AS record_count FROM 'graphs' "
                : "SELECT COUNT(*) AS record_count FROM 'graphs' ";

            ret += "WHERE graphs.guid IS NOT NULL ";

            if (tenantGuid != null)
                ret += "AND graphs.tenantguid = '" + tenantGuid.Value.ToString() + "' ";

            if (labels != null && labels.Count > 0)
            {
                foreach (string label in labels)
                {
                    ret += "AND EXISTS (SELECT 1 FROM 'labels' " +
                           "WHERE labels.graphguid = graphs.guid " +
                           "AND labels.tenantguid = graphs.tenantguid " +
                           "AND labels.nodeguid IS NULL " +
                           "AND labels.edgeguid IS NULL " +
                           "AND labels.label = '" + Sanitizer.Sanitize(label) + "') ";
                }
            }

            if (tags != null && tags.Count > 0)
            {
                foreach (string key in tags.AllKeys)
                {
                    string val = tags.Get(key);
                    ret += "AND EXISTS (SELECT 1 FROM 'tags' " +
                           "WHERE tags.graphguid = graphs.guid " +
                           "AND tags.tenantguid = graphs.tenantguid " +
                           "AND tags.nodeguid IS NULL " +
                           "AND tags.edgeguid IS NULL " +
                           "AND tags.tagkey = '" + Sanitizer.Sanitize(key) + "' ";

                    if (!String.IsNullOrEmpty(val))
                        ret += "AND tags.tagvalue = '" + Sanitizer.Sanitize(val) + "' ";
                    else
                        ret += "AND tags.tagvalue IS NULL ";

                    ret += ") ";
                }
            }

            if (graphFilter != null)
            {
                string filterClause = Converters.ExpressionToWhereClause("graphs", graphFilter);
                if (!String.IsNullOrEmpty(filterClause))
                    ret += "AND (" + filterClause + ") ";
            }

            if (dataQuery != null)
                ret += "AND " + Converters.DataQueryToWhereClause("graphs", dataQuery) + " ";

            if (marker != null)
            {
                ret += "AND " + MarkerWhereClause(order, marker) + " ";
            }

            ret += ";";

            return ret;
        }

        internal static string Update(Graph graph)
        {
            if (graph == null) throw new ArgumentNullException(nameof(graph));

            string ret = string.Empty;

            ret +=
                "UPDATE 'graphs' SET " +
                "name = '" + Sanitizer.Sanitize(graph.Name) + "', " +
                "lastupdateutc = '" + DateTime.UtcNow.ToString(TimestampFormat) + "', ";

            // Vector index fields
            if (graph.VectorIndexType.HasValue) ret += "vectorindextype = '" + graph.VectorIndexType.Value.ToString() + "', ";
            else ret += "vectorindextype = null, ";

            if (!string.IsNullOrEmpty(graph.VectorIndexFile)) ret += "vectorindexfile = '" + Sanitizer.Sanitize(graph.VectorIndexFile) + "', ";
            else ret += "vectorindexfile = null, ";

            if (graph.VectorIndexThreshold.HasValue) ret += "vectorindexthreshold = " + graph.VectorIndexThreshold.Value + ", ";
            else ret += "vectorindexthreshold = null, ";

            if (graph.VectorDimensionality.HasValue) ret += "vectordimensionality = " + graph.VectorDimensionality.Value + ", ";
            else ret += "vectordimensionality = null, ";

            if (graph.VectorIndexM.HasValue) ret += "vectorindexm = " + graph.VectorIndexM.Value + ", ";
            else ret += "vectorindexm = null, ";

            if (graph.VectorIndexEf.HasValue) ret += "vectorindexef = " + graph.VectorIndexEf.Value + ", ";
            else ret += "vectorindexef = null, ";

            if (graph.VectorIndexEfConstruction.HasValue) ret += "vectorindexefconstruction = " + graph.VectorIndexEfConstruction.Value + ", ";
            else ret += "vectorindexefconstruction = null, ";

            ret += "vectorindexdirty = " + (graph.VectorIndexDirty ? "1" : "0") + ", ";

            if (graph.VectorIndexDirtyUtc.HasValue) ret += "vectorindexdirtyutc = '" + graph.VectorIndexDirtyUtc.Value.ToString(TimestampFormat) + "', ";
            else ret += "vectorindexdirtyutc = null, ";

            if (!string.IsNullOrEmpty(graph.VectorIndexDirtyReason)) ret += "vectorindexdirtyreason = '" + Sanitizer.Sanitize(graph.VectorIndexDirtyReason) + "', ";
            else ret += "vectorindexdirtyreason = null, ";

            if (graph.Data == null) ret += "data = null ";
            else ret += "data = '" + Sanitizer.SanitizeJson(Serializer.SerializeJson(graph.Data, false)) + "' ";

            ret +=
                "WHERE guid = '" + graph.GUID + "' " +
                "AND tenantguid = '" + graph.TenantGUID + "'; ";

            ret +=
                "DELETE FROM 'labels' WHERE " +
                "tenantguid = '" + graph.TenantGUID + "' " +
                "AND graphguid = '" + graph.GUID + "' " +
                "AND nodeguid IS NULL " +
                "AND edgeguid IS NULL; ";

            ret +=
                "DELETE FROM 'tags' WHERE " +
                "tenantguid = '" + graph.TenantGUID + "' " +
                "AND graphguid = '" + graph.GUID + "' " +
                "AND nodeguid IS NULL " +
                "AND edgeguid IS NULL; ";

            ret +=
                "DELETE FROM 'vectors' WHERE " +
                "tenantguid = '" + graph.TenantGUID + "' " +
                "AND graphguid = '" + graph.GUID + "' " +
                "AND nodeguid IS NULL " +
                "AND edgeguid IS NULL; ";

            if (graph.Labels != null && graph.Labels.Count > 0)
            {
                List<LabelMetadata> labels = LabelMetadata.FromListString(
                    graph.TenantGUID,
                    graph.GUID,
                    null,
                    null,
                    graph.Labels);

                foreach (LabelMetadata label in labels)
                {
                    ret +=
                        "INSERT INTO 'labels' " +
                        "(guid, tenantguid, graphguid, nodeguid, edgeguid, label, createdutc, lastupdateutc) VALUES " +
                        "('" + label.GUID + "', " +
                        "'" + graph.TenantGUID + "', " +
                        "'" + graph.GUID + "', " +
                        "NULL, " +
                        "NULL, " +
                        "'" + Sanitizer.Sanitize(label.Label) + "', " +
                        "'" + label.CreatedUtc.ToString(TimestampFormat) + "', " +
                        "'" + DateTime.UtcNow.ToString(TimestampFormat) + "'); ";
                }
            }

            if (graph.Tags != null && graph.Tags.Count > 0)
            {
                List<TagMetadata> tags = TagMetadata.FromNameValueCollection(
                    graph.TenantGUID,
                    graph.GUID,
                    null,
                    null,
                    graph.Tags);

                foreach (TagMetadata tag in tags)
                {
                    ret +=
                        "INSERT INTO 'tags' " +
                        "(guid, tenantguid, graphguid, nodeguid, edgeguid, tagkey, tagvalue, createdutc, lastupdateutc) VALUES " +
                        "('" + tag.GUID + "', " +
                        "'" + graph.TenantGUID + "', " +
                        "'" + graph.GUID + "', " +
                        "NULL, " +
                        "NULL, " +
                        "'" + Sanitizer.Sanitize(tag.Key) + "', " +
                        "'" + Sanitizer.Sanitize(tag.Value) + "', " +
                        "'" + tag.CreatedUtc.ToString(TimestampFormat) + "', " +
                        "'" + DateTime.UtcNow.ToString(TimestampFormat) + "'); ";
                }
            }

            if (graph.Vectors != null && graph.Vectors.Count > 0)
            {
                foreach (VectorMetadata vector in graph.Vectors)
                {
                    string vectorsString = string.Empty;
                    if (vector.Vectors != null && vector.Vectors.Count > 0)
                    {
                        vectorsString = Converters.VectorToSqlLiteral(vector.Vectors);
                    }

                    ret +=
                        "INSERT INTO 'vectors' " +
                        "(guid, tenantguid, graphguid, nodeguid, edgeguid, model, dimensionality, content, embeddings, createdutc, lastupdateutc) VALUES " +
                        "('" + vector.GUID + "', " +
                        "'" + graph.TenantGUID + "', " +
                        "'" + graph.GUID + "', " +
                        "NULL, " +
                        "NULL, " +
                        "'" + Sanitizer.Sanitize(vector.Model) + "', " +
                        vector.Dimensionality + ", " +
                        "'" + Sanitizer.Sanitize(vector.Content) + "', " +
                        vectorsString + ", " +
                        "'" + vector.CreatedUtc.ToString(TimestampFormat) + "', " +
                        "'" + DateTime.UtcNow.ToString(TimestampFormat) + "'); ";
                }
            }

            ret += "SELECT * FROM 'graphs' WHERE guid = '" + graph.GUID + "' AND tenantguid = '" + graph.TenantGUID + "';";
            return ret;
        }

        internal static string SetVectorIndexDirty(Guid tenantGuid, Guid graphGuid, bool dirty, string reason = null)
        {
            DateTime now = DateTime.UtcNow;

            string ret =
                "UPDATE 'graphs' SET " +
                "vectorindexdirty = " + (dirty ? "1" : "0") + ", " +
                "vectorindexdirtyutc = " + (dirty ? "'" + now.ToString(TimestampFormat) + "'" : "null") + ", " +
                "vectorindexdirtyreason = " + (dirty && !String.IsNullOrEmpty(reason) ? "'" + Sanitizer.Sanitize(reason) + "'" : "null") + ", " +
                "lastupdateutc = '" + now.ToString(TimestampFormat) + "' " +
                "WHERE tenantguid = '" + tenantGuid + "' " +
                "AND guid = '" + graphGuid + "'; ";

            ret += "SELECT * FROM 'graphs' WHERE guid = '" + graphGuid + "' AND tenantguid = '" + tenantGuid + "';";
            return ret;
        }

        internal static string DeleteAllInTenant(Guid tenantGuid)
        {
            string ret = string.Empty;

            // Delete all edge metadata first
            ret += "DELETE FROM 'labels' WHERE tenantguid = '" + tenantGuid + "' AND edgeguid IS NOT NULL; ";
            ret += "DELETE FROM 'tags' WHERE tenantguid = '" + tenantGuid + "' AND edgeguid IS NOT NULL; ";
            ret += "DELETE FROM 'vectors' WHERE tenantguid = '" + tenantGuid + "' AND edgeguid IS NOT NULL; ";

            // Delete all node metadata
            ret += "DELETE FROM 'labels' WHERE tenantguid = '" + tenantGuid + "' AND nodeguid IS NOT NULL; ";
            ret += "DELETE FROM 'tags' WHERE tenantguid = '" + tenantGuid + "' AND nodeguid IS NOT NULL; ";
            ret += "DELETE FROM 'vectors' WHERE tenantguid = '" + tenantGuid + "' AND nodeguid IS NOT NULL; ";

            // Delete all graph metadata
            ret += "DELETE FROM 'labels' WHERE tenantguid = '" + tenantGuid + "' AND graphguid IS NOT NULL AND nodeguid IS NULL AND edgeguid IS NULL; ";
            ret += "DELETE FROM 'tags' WHERE tenantguid = '" + tenantGuid + "' AND graphguid IS NOT NULL AND nodeguid IS NULL AND edgeguid IS NULL; ";
            ret += "DELETE FROM 'vectors' WHERE tenantguid = '" + tenantGuid + "' AND graphguid IS NOT NULL AND nodeguid IS NULL AND edgeguid IS NULL; ";

            // Delete all edges
            ret += "DELETE FROM 'edges' WHERE tenantguid = '" + tenantGuid + "'; ";

            // Delete all nodes
            ret += "DELETE FROM 'nodes' WHERE tenantguid = '" + tenantGuid + "'; ";

            // Finally delete all graphs
            ret += "DELETE FROM 'graphs' WHERE tenantguid = '" + tenantGuid + "'; ";

            return ret;
        }

        internal static string Delete(Guid tenantGuid, Guid graphGuid)
        {
            string ret = string.Empty;

            // Delete all edge metadata first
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

            // Delete graph-specific metadata (not associated with nodes or edges)
            ret +=
                "DELETE FROM 'labels' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND nodeguid IS NULL " +
                "AND edgeguid IS NULL; ";

            ret +=
                "DELETE FROM 'tags' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND nodeguid IS NULL " +
                "AND edgeguid IS NULL; ";

            ret +=
                "DELETE FROM 'vectors' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "' " +
                "AND nodeguid IS NULL " +
                "AND edgeguid IS NULL; ";

            // Delete all edges in the graph
            ret +=
                "DELETE FROM 'edges' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "'; ";

            // Delete all nodes in the graph
            ret +=
                "DELETE FROM 'nodes' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND graphguid = '" + graphGuid + "'; ";

            // Finally delete the graph itself
            ret +=
                "DELETE FROM 'graphs' WHERE " +
                "tenantguid = '" + tenantGuid + "' " +
                "AND guid = '" + graphGuid + "'; ";

            return ret;
        }

        internal static string GetStatistics(Guid? tenantGuid, Guid? graphGuid)
        {
            string ret = "SELECT " +
                "g.tenantguid, " +
                "g.guid, " +
                "(SELECT COUNT(DISTINCT guid) FROM nodes WHERE tenantguid = g.tenantguid AND graphguid = g.guid) AS nodes, " +
                "(SELECT COUNT(DISTINCT guid) FROM edges WHERE tenantguid = g.tenantguid AND graphguid = g.guid) AS edges, " +
                "(SELECT COUNT(DISTINCT guid) FROM labels WHERE tenantguid = g.tenantguid AND graphguid = g.guid) AS labels, " +
                "(SELECT COUNT(DISTINCT guid) FROM tags WHERE tenantguid = g.tenantguid AND graphguid = g.guid) AS tags, " +
                "(SELECT COUNT(DISTINCT guid) FROM vectors WHERE tenantguid = g.tenantguid AND graphguid = g.guid) AS vectors " +
                "FROM graphs g";

            // Build WHERE clause for graphs table
            List<string> conditions = new List<string>();

            if (tenantGuid != null)
            {
                conditions.Add("g.tenantguid = '" + tenantGuid.Value + "'");
            }

            if (graphGuid != null)
            {
                conditions.Add("g.guid = '" + graphGuid.Value + "'");
            }

            if (conditions.Count > 0)
            {
                ret += " WHERE " + string.Join(" AND ", conditions);
            }

            ret += "; ";
            return ret;
        }

        internal static string CountLabelsForSubgraph(Guid tenantGuid, Guid graphGuid, List<Guid> nodeGuids, List<Guid> edgeGuids)
        {
            string ret = "SELECT COUNT(DISTINCT guid) FROM (";

            if (nodeGuids != null && nodeGuids.Count > 0)
            {
                string nodeGuidList = "(" + string.Join(", ", nodeGuids.Select(g => "'" + g + "'")) + ")";
                ret += "SELECT guid FROM labels WHERE tenantguid = '" + tenantGuid + "' AND graphguid = '" + graphGuid + "' AND nodeguid IN " + nodeGuidList;
            }

            if (edgeGuids != null && edgeGuids.Count > 0)
            {
                string edgeGuidList = "(" + string.Join(", ", edgeGuids.Select(g => "'" + g + "'")) + ")";
                if (nodeGuids != null && nodeGuids.Count > 0)
                {
                    ret += " UNION ";
                }
                ret += "SELECT guid FROM labels WHERE tenantguid = '" + tenantGuid + "' AND graphguid = '" + graphGuid + "' AND edgeguid IN " + edgeGuidList;
            }

            if ((nodeGuids == null || nodeGuids.Count == 0) && (edgeGuids == null || edgeGuids.Count == 0))
                ret += "SELECT guid FROM labels WHERE 1=0";

            ret += ");";
            return ret;
        }

        internal static string CountTagsForSubgraph(Guid tenantGuid, Guid graphGuid, List<Guid> nodeGuids, List<Guid> edgeGuids)
        {
            string ret = "SELECT COUNT(DISTINCT guid) FROM (";

            if (nodeGuids != null && nodeGuids.Count > 0)
            {
                string nodeGuidList = "(" + string.Join(", ", nodeGuids.Select(g => "'" + g + "'")) + ")";
                ret += "SELECT guid FROM tags WHERE tenantguid = '" + tenantGuid + "' AND graphguid = '" + graphGuid + "' AND nodeguid IN " + nodeGuidList;
            }

            if (edgeGuids != null && edgeGuids.Count > 0)
            {
                string edgeGuidList = "(" + string.Join(", ", edgeGuids.Select(g => "'" + g + "'")) + ")";
                if (nodeGuids != null && nodeGuids.Count > 0)
                {
                    ret += " UNION ";
                }
                ret += "SELECT guid FROM tags WHERE tenantguid = '" + tenantGuid + "' AND graphguid = '" + graphGuid + "' AND edgeguid IN " + edgeGuidList;
            }

            if ((nodeGuids == null || nodeGuids.Count == 0) && (edgeGuids == null || edgeGuids.Count == 0))
                ret += "SELECT guid FROM tags WHERE 1=0";

            ret += ");";
            return ret;
        }

        internal static string CountVectorsForSubgraph(Guid tenantGuid, Guid graphGuid, List<Guid> nodeGuids, List<Guid> edgeGuids)
        {
            string ret = "SELECT COUNT(DISTINCT guid) FROM (";

            if (nodeGuids != null && nodeGuids.Count > 0)
            {
                string nodeGuidList = "(" + string.Join(", ", nodeGuids.Select(g => "'" + g + "'")) + ")";
                ret += "SELECT guid FROM vectors WHERE tenantguid = '" + tenantGuid + "' AND graphguid = '" + graphGuid + "' AND nodeguid IN " + nodeGuidList + " AND edgeguid IS NULL";
            }

            if (edgeGuids != null && edgeGuids.Count > 0)
            {
                string edgeGuidList = "(" + string.Join(", ", edgeGuids.Select(g => "'" + g + "'")) + ")";
                if (nodeGuids != null && nodeGuids.Count > 0)
                {
                    ret += " UNION ";
                }
                ret += "SELECT guid FROM vectors WHERE tenantguid = '" + tenantGuid + "' AND graphguid = '" + graphGuid + "' AND edgeguid IN " + edgeGuidList + " AND nodeguid IS NULL";
            }

            if ((nodeGuids == null || nodeGuids.Count == 0) && (edgeGuids == null || edgeGuids.Count == 0))
                ret += "SELECT guid FROM vectors WHERE 1=0";

            ret += ");";
            return ret;
        }

        private static string OrderByClause(EnumerationOrderEnum order)
        {
            switch (order)
            {
                case EnumerationOrderEnum.CreatedAscending:
                    return KeysetOrdering.OrderBy(false, "graphs.createdutc", "graphs.guid");
                case EnumerationOrderEnum.GuidAscending:
                    return KeysetOrdering.OrderBy(false, "graphs.guid");
                case EnumerationOrderEnum.GuidDescending:
                    return KeysetOrdering.OrderBy(true, "graphs.guid");
                case EnumerationOrderEnum.NameAscending:
                    return KeysetOrdering.OrderBy(false, "graphs.name", "graphs.guid");
                case EnumerationOrderEnum.NameDescending:
                    return KeysetOrdering.OrderBy(true, "graphs.name", "graphs.guid");
                default:
                    return KeysetOrdering.OrderBy(true, "graphs.createdutc", "graphs.guid");
            }
        }

        private static string MarkerWhereClause(EnumerationOrderEnum order, Graph marker)
        {
            switch (order)
            {
                case EnumerationOrderEnum.CreatedAscending:
                    return KeysetOrdering.After(false, new string[] { "graphs.createdutc", "graphs.guid" }, new string[] { "'" + marker.CreatedUtc.ToString(TimestampFormat) + "'", "'" + marker.GUID + "'" });
                case EnumerationOrderEnum.GuidAscending:
                    return KeysetOrdering.After(false, new string[] { "graphs.guid" }, new string[] { "'" + marker.GUID + "'" });
                case EnumerationOrderEnum.GuidDescending:
                    return KeysetOrdering.After(true, new string[] { "graphs.guid" }, new string[] { "'" + marker.GUID + "'" });
                case EnumerationOrderEnum.NameAscending:
                    return KeysetOrdering.After(false, new string[] { "graphs.name", "graphs.guid" }, new string[] { "'" + Sanitizer.Sanitize(marker.Name) + "'", "'" + marker.GUID + "'" });
                case EnumerationOrderEnum.NameDescending:
                    return KeysetOrdering.After(true, new string[] { "graphs.name", "graphs.guid" }, new string[] { "'" + Sanitizer.Sanitize(marker.Name) + "'", "'" + marker.GUID + "'" });
                default:
                    return KeysetOrdering.After(true, new string[] { "graphs.createdutc", "graphs.guid" }, new string[] { "'" + marker.CreatedUtc.ToString(TimestampFormat) + "'", "'" + marker.GUID + "'" });
            }
        }
    }
}



