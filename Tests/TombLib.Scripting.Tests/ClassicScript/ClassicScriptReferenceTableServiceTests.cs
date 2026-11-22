using System.Data;
using TombLib.Scripting.ClassicScript.ReferenceTables;

namespace TombLib.Scripting.Tests;

// The rows are the language service's Script Catalog; these tests hold what the Reference Browser of the current studio reads from
// the tables: the table names, the column names and the text cells.
[TestClass]
public class ClassicScriptReferenceTableServiceTests
{
	private readonly ClassicScriptReferenceTableService _service = new();

	[TestMethod]
	[DataRow("MnemonicConstants")]
	[DataRow("EnemyDamageValues")]
	[DataRow("KeyboardScancodes")]
	[DataRow("OCBList")]
	[DataRow("OldCommandsList")]
	[DataRow("NewCommandsList")]
	[DataRow("SoundIndices")]
	[DataRow("MoveableSlotIndices")]
	[DataRow("StaticObjectIndices")]
	[DataRow("VariablePlaceholders")]
	public void GetTable_EveryCategoryOfTheBrowser_HasRows(string tableName)
	{
		DataTable table = _service.GetTable(tableName);

		Assert.IsTrue(table.Rows.Count > 0, tableName);
		Assert.IsTrue(table.Columns.Cast<DataColumn>().All(column => column.DataType == typeof(string)));
	}

	[TestMethod]
	public void GetTable_IsCaseInsensitive()
		=> Assert.AreEqual(_service.GetTable("SoundIndices").Rows.Count, _service.GetTable("soundindices").Rows.Count);

	[TestMethod]
	public void GetTable_MnemonicConstants_NameTheMacroColumnFlag()
	{
		DataTable table = _service.GetTable("MnemonicConstants");

		CollectionAssert.AreEqual(new[] { "decimal", "hex", "flag" }, table.Columns.Cast<DataColumn>().Select(column => column.ColumnName).ToArray());

		DataRow row = table.Rows.Cast<DataRow>().Single(candidate => (string)candidate["flag"] == "ADD_BLOOD");

		Assert.AreEqual("3", row["decimal"]);
		Assert.AreEqual("$0003", row["hex"]);
	}

	[TestMethod]
	public void GetTable_EnemyDamageValues_KeepsTheEmptyArgumentCells()
	{
		DataTable table = _service.GetTable("EnemyDamageValues");

		CollectionAssert.AreEqual(
			new[] { "decimal", "flag", "argument1", "argument2", "argument3" },
			table.Columns.Cast<DataColumn>().Select(column => column.ColumnName).ToArray());

		DataRow jeep = table.Rows.Cast<DataRow>().Single(candidate => (string)candidate["flag"] == "JEEP");

		Assert.AreEqual("-1000 to +1000 (Default: 150) <Collision shock>", jeep["argument1"]);
		Assert.AreEqual(string.Empty, jeep["argument2"]);
		Assert.AreEqual(string.Empty, jeep["argument3"]);
	}

	[TestMethod]
	public void GetTable_NameColumnsAreCalledName()
	{
		DataTable ocbs = _service.GetTable("OCBList");

		Assert.AreEqual("Name", ocbs.Columns[0].ColumnName);
		Assert.AreEqual("_NEW Animating", ocbs.Rows[0]["Name"]);
		Assert.IsTrue(_service.GetTable("OldCommandsList").Rows.Cast<DataRow>().Any(row => (string)row["Name"] == "Legend="));
		Assert.IsTrue(_service.GetTable("NewCommandsList").Rows.Cast<DataRow>().Any(row => (string)row["Name"] == "#DEFINE"));
	}

	[TestMethod]
	public void GetTable_SlotTables_FallBackToTheStockObjectsWithoutAProjectEnvironment()
	{
		// The default source has no engine folder, so the slot lists are the stock ones of the compiler.
		Assert.AreEqual("LARA", (string)_service.GetTable("MoveableSlotIndices").Rows[0]["flag"]);
		Assert.IsTrue(_service.GetTable("StaticObjectIndices").Rows.Count > 100);
	}

	[TestMethod]
	public void GetTable_UnknownCategory_IsAnEmptyTable()
	{
		DataTable table = _service.GetTable("NoSuchCategory");

		Assert.AreEqual(0, table.Columns.Count);
		Assert.AreEqual(0, table.Rows.Count);
	}
}
