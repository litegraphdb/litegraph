/**
 * Enum for enumeration order.
 * @enum {string}
 */
export const EnumerationOrderEnum = Object.freeze({
  CreatedAscending: 'CreatedAscending', // Created ascending order
  CreatedDescending: 'CreatedDescending', // Created descending order
  NameAscending: 'NameAscending', // Name ascending order
  NameDescending: 'NameDescending', // Name descending order
  GuidAscending: 'GuidAscending', // GUID ascending order
  GuidDescending: 'GuidDescending', // GUID descending order
  CostAscending: 'CostAscending', // Cost ascending order
  CostDescending: 'CostDescending', // Cost descending order
  MostConnected: 'MostConnected', // Most connected first (nodes)
  LeastConnected: 'LeastConnected', // Least connected first (nodes)
  Relevance: 'Relevance', // Highest DataQuery TF-IDF score first, ties by GUID ascending; requires a non-empty DataQuery (Server 10.3+)
});
