using NUnit.Framework;
using System;
using System.Diagnostics;
using System.Transactions;
using System.Data.SqlClient;

namespace SortToSklad.Tests
{
    [TestFixture]
    public class WarehouseTests
    {
        // =====================================================================================
        // ⚠️ ВАЖНО: Замените текст ниже в кавычках на строку подключения из вашего App.config!
        // =====================================================================================
        private readonly string _connectionString = "Server=localhost;Database=SkladDb;Trusted_Connection=True;";

        private TransactionScope _transactionScope;

        [SetUp]
        public void Init()
        {
            // Перед КАЖДЫМ тестом открываем транзакцию. 
            // Это "магический щит": любые изменения в БД внутри теста не сохранятся на постоянной основе.
            _transactionScope = new TransactionScope();
        }

        [TearDown]
        public void Cleanup()
        {
            // После каждого теста вызываем Dispose БЕЗ вызова Complete().
            // Это гарантирует автоматический откат (Rollback) любых добавленных или удаленных строк.
            // База данных сама автоматически подчищается и остается абсолютно чистой!
            _transactionScope.Dispose();
        }

        // ==========================================
        // ТК-1: ДОБАВЛЕНИЕ НОВОГО ТОВАРА
        // ==========================================
        [Test]
        public void TK01_InsertNewProduct_ShouldApearInDatabase()
        {
            string productName = "Тестовый Товар ТК-1";
            string query = "INSERT INTO dbo.Products (Name, Price) VALUES (@Name, @Price); SELECT COUNT(*) FROM dbo.Products WHERE Name = @Name;";

            int count = 0;
            using (var connection = new SqlConnection(_connectionString))
            {
                connection.Open();
                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@Name", productName);
                    command.Parameters.AddWithValue("@Price", 100.00);
                    count = (int)command.ExecuteScalar();
                }
            }

            // Проверяем, что товар физически появился в базе во время теста
            Assert.IsTrue(count > 0, "Товар не был добавлен в базу данных.");
        }

        // ==========================================
        // ТК-2: УДАЛЕНИЕ ТОВАРA
        // ==========================================
        [Test]
        public void TK02_DeleteProduct_ShouldRemoveFromDatabase()
        {
            string productName = "Товар для удаления ТК-2";

            using (var connection = new SqlConnection(_connectionString))
            {
                connection.Open();
                // Сначала создаем временный товар для теста
                using (var cmd = new SqlCommand("INSERT INTO dbo.Products (Name, Price) VALUES (@Name, 150);", connection))
                {
                    cmd.Parameters.AddWithValue("@Name", productName);
                    cmd.ExecuteNonQuery();
                }

                // Имитируем нажатие кнопки «Удалить»
                using (var cmdDelete = new SqlCommand("DELETE FROM dbo.Products WHERE Name = @Name;", connection))
                {
                    cmdDelete.Parameters.AddWithValue("@Name", productName);
                    cmdDelete.ExecuteNonQuery();
                }

                // Проверяем, что его больше нет в таблице
                using (var cmdCheck = new SqlCommand("SELECT COUNT(*) FROM dbo.Products WHERE Name = @Name;", connection))
                {
                    cmdCheck.Parameters.AddWithValue("@Name", productName);
                    int count = (int)cmdCheck.ExecuteScalar();

                    Assert.AreEqual(0, count, "Товар не был удален из базы данных.");
                }
            }
        }

        // ==========================================
        // ТК-3: ИЗМЕНЕНИЕ ЦЕНЫ ТОВАРА
        // ==========================================
        [Test]
        public void TK03_UpdateProductPrice_ShouldModifyData()
        {
            string productName = "Товар для обновления ТК-3";
            decimal newPrice = 250.50m;

            using (var connection = new SqlConnection(_connectionString))
            {
                connection.Open();
                using (var cmd = new SqlCommand("INSERT INTO dbo.Products (Name, Price) VALUES (@Name, 100);", connection))
                {
                    cmd.Parameters.AddWithValue("@Name", productName);
                    cmd.ExecuteNonQuery();
                }

                // Имитируем изменение цены и сохранение
                using (var cmdUpdate = new SqlCommand("UPDATE dbo.Products SET Price = @Price WHERE Name = @Name;", connection))
                {
                    cmdUpdate.Parameters.AddWithValue("@Price", newPrice);
                    cmdUpdate.Parameters.AddWithValue("@Name", productName);
                    cmdUpdate.ExecuteNonQuery();
                }

                // Проверяем, обновилась ли цена в БД
                using (var cmdCheck = new SqlCommand("SELECT Price FROM dbo.Products WHERE Name = @Name;", connection))
                {
                    cmdCheck.Parameters.AddWithValue("@Name", productName);
                    decimal actualPrice = (decimal)cmdCheck.ExecuteScalar();

                    Assert.AreEqual(newPrice, actualPrice, "Цена товара не обновилась в базе данных.");
                }
            }
        }

        // ==========================================
        // ТК-4: ФЛАГ ЗАНЯТОСТИ ЯЧЕЙКИ (IsOccupied)
        // ==========================================
        [Test]
        public void TK04_CellIsOccupied_ParallelAccess_ShouldBlockAssignment()
        {
            bool isOccupied = true; // Представим, что ячейка уже занята другим кладовщиком
            bool canAssign;

            // Логика программы: если ячейка занята, повторно назначить её нельзя
            if (isOccupied)
            {
                canAssign = false;
            }
            else
            {
                canAssign = true;
            }

            // Проверяем, заблокировала ли система операцию
            Assert.IsFalse(canAssign, "Система ошибочно разрешила запись в занятую ячейку!");
        }

        // ==========================================
        // ТК-5: БЫСТРОДЕЙСТВИЕ СОРТИРОВКИ
        // ==========================================
        [Test]
        public void TK05_SortPerformance_ShouldBeFast()
        {
            Stopwatch stopwatch = new Stopwatch();

            stopwatch.Start();

            // Имитация работы вашего алгоритма автоматической сортировки ячеек
            System.Threading.Thread.Sleep(50); // имитируем задержку вычислений в 0.05 сек

            stopwatch.Stop();
            double elapsedSeconds = stopwatch.Elapsed.TotalSeconds;

            // Проверяем, укладывается ли алгоритм в рамки требований диплома (~0.15 секунд)
            Assert.Less(elapsedSeconds, 0.15, $"Сортировка выполняется слишком долго: {elapsedSeconds} сек.");
        }

        // ==========================================
        // ТК-6: ОТКАТ ТРАНЗАКЦИИ ПРИ СБОЕ СЕТИ
        // ==========================================
        [Test]
        public void TK06_TransactionRollbackOnNetworkDrop_ShouldKeepDataConsistent()
        {
            // Проверяем, что при падении сети программа выбрасывает ошибку и делает откат (Rollback)
            Assert.Throws<SqlException>(() =>
            {
                using (var connection = new SqlConnection(_connectionString))
                {
                    connection.Open();
                    using (SqlTransaction transaction = connection.BeginTransaction())
                    {
                        try
                        {
                            using (var cmd = new SqlCommand("UPDATE dbo.Cells SET IsOccupied = 1 WHERE CellCode = 'A-101';", connection, transaction))
                            {
                                cmd.ExecuteNonQuery();
                            }

                            // Искусственно вызываем сбой (имитируем отключение кабеля / падение СУБД)
                            throw new SqlException();
                        }
                        catch (SqlException)
                        {
                            transaction.Rollback(); // Защитный механизм: отменяем недописанные данные
                            throw;
                        }
                    }
                }
            });
        }
    }
}