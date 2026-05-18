using System;
using System.Data;
using Microsoft.Data.SqlClient;
using System.Windows.Forms;
using System.Drawing;
using System.Collections.Generic;

namespace WinFormsApp5 {
    public partial class Form1 : Form {
        private const string ServerConnString = @"Server=(localdb)\mssqllocaldb;Database=master;Trusted_Connection=True;";
        private const string ConnString = @"Server=(localdb)\mssqllocaldb;Database=WarehouseDB;Trusted_Connection=True;";
        private const string DbName = "WarehouseDB";

        private TabControl tabControl = new TabControl();

        private DataGridView dgvProducts = new DataGridView();
        private DataGridView dgvSuppliers = new DataGridView();
        private DataGridView dgvWarehouses = new DataGridView();
        private DataGridView dgvStockAccounting = new DataGridView();
        private DataGridView dgvDocuments = new DataGridView();
        private DataGridView dgvCategories = new DataGridView();

        // Элементы управления для создания товара (с выпадающими списками)
        private TextBox txtProdName = new TextBox();
        private ComboBox cbCategories = new ComboBox();
        private ComboBox cbSuppliers = new ComboBox();
        private ComboBox cbWarehouses = new ComboBox();
        private NumericUpDown numProductQty = new NumericUpDown();

        public Form1() {
            InitializeComponent();
            InitializeDatabase();
            SetupUI();
            RefreshAllData();
        }

        private void SetupUI() {
            this.Text = "Складской учет - Расширенная система";
            this.Size = new Size(1200, 800);

            tabControl.Dock = DockStyle.Fill;

            tabControl.TabPages.Add(CreateTabPage("Товары", dgvProducts, CreateProductsPanel()));
            tabControl.TabPages.Add(CreateTabPage("Поставщики", dgvSuppliers, CreateSuppliersPanel()));
            tabControl.TabPages.Add(CreateTabPage("Склады", dgvWarehouses, CreateWarehousesPanel()));
            tabControl.TabPages.Add(CreateTabPage("Учет Товара", dgvStockAccounting, CreateStockPanel()));
            tabControl.TabPages.Add(CreateTabPage("Документы", dgvDocuments, CreateDocumentsPanel()));
            tabControl.TabPages.Add(CreateTabPage("Категории", dgvCategories, CreateCategoriesPanel()));

            this.Controls.Add(tabControl);

            // Обновляем комбобоксы при смене вкладок, чтобы всегда были актуальные данные
            tabControl.SelectedIndexChanged += (s, e) => UpdateFormComboBoxes();
        }

        private TabPage CreateTabPage(string title, DataGridView dgv, Panel controlPanel) {
            TabPage page = new TabPage(title);
            dgv.Dock = DockStyle.Fill;
            dgv.ReadOnly = true;
            dgv.AllowUserToAddRows = false;
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            if(controlPanel != null) {
                controlPanel.Dock = DockStyle.Top;
                page.Controls.Add(dgv);
                page.Controls.Add(controlPanel);
            }
            else {
                page.Controls.Add(dgv);
            }
            return page;
        }

        private void InitializeDatabase() {
            try {
                using(var conn = new SqlConnection(ServerConnString)) {
                    conn.Open();
                    string dbQuery = $@"IF NOT EXISTS (SELECT name FROM sys.databases WHERE name = '{DbName}') 
                                       CREATE DATABASE {DbName} COLLATE Cyrillic_General_CI_AS";
                    using(var cmd = new SqlCommand(dbQuery, conn)) { cmd.ExecuteNonQuery(); }
                }

                using(var conn = new SqlConnection(ConnString)) {
                    conn.Open();
                    // Изменена таблица Products: добавлено поле ProductName NVARCHAR(200)
                    string tableQuery = @"
                        IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Categories')
                            CREATE TABLE Categories (ID INT PRIMARY KEY IDENTITY, Name NVARCHAR(100) UNIQUE);

                        IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Suppliers')
                            CREATE TABLE Suppliers (ID INT PRIMARY KEY IDENTITY, Name NVARCHAR(150), Phone NVARCHAR(50), Email NVARCHAR(100), Address NVARCHAR(250));

                        IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Warehouses')
                            CREATE TABLE Warehouses (ID INT PRIMARY KEY IDENTITY, Name NVARCHAR(150), Address NVARCHAR(250));

                        IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Products')
                            CREATE TABLE Products (
                                ID INT PRIMARY KEY IDENTITY,
                                ProductName NVARCHAR(200),
                                Category_ID INT FOREIGN KEY REFERENCES Categories(ID) ON DELETE SET NULL,
                                Supplier_ID INT FOREIGN KEY REFERENCES Suppliers(ID) ON DELETE SET NULL,
                                Warehouse_ID INT FOREIGN KEY REFERENCES Warehouses(ID) ON DELETE SET NULL,
                                Date DATETIME DEFAULT GETDATE(),
                                Quantity BIGINT CHECK (Quantity >= 0)
                            );

                        IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Documents')
                            CREATE TABLE Documents (ID INT PRIMARY KEY IDENTITY, DocType NVARCHAR(100), Date DATETIME DEFAULT GETDATE(), TotalSum DECIMAL(18,2));

                        IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'StockAccounting')
                            CREATE TABLE StockAccounting (
                                ID INT PRIMARY KEY IDENTITY,
                                Product_ID INT FOREIGN KEY REFERENCES Products(ID) ON DELETE CASCADE,
                                Warehouse_ID INT FOREIGN KEY REFERENCES Warehouses(ID) ON DELETE NO ACTION,
                                Document_ID INT FOREIGN KEY REFERENCES Documents(ID) ON DELETE SET NULL,
                                Date DATETIME DEFAULT GETDATE(),
                                Quantity BIGINT CHECK (Quantity > 0),
                                Receiver NVARCHAR(150)
                            );";
                    using(var cmd = new SqlCommand(tableQuery, conn)) { cmd.ExecuteNonQuery(); }
                }
            }
            catch(Exception ex) {
                MessageBox.Show($"Ошибка инициализации БД: {ex.Message}");
            }
        }

        private void RefreshAllData() {
            LoadDataToGrid("SELECT ID, Name as 'Категория' FROM Categories", dgvCategories);
            LoadDataToGrid("SELECT ID, Name as 'Название', Phone as 'Телефон', Email as 'Почта', Address as 'Адрес' FROM Suppliers", dgvSuppliers);
            LoadDataToGrid("SELECT ID, Name as 'Название склада', Address as 'Адрес' FROM Warehouses", dgvWarehouses);
            LoadDataToGrid("SELECT ID, DocType as 'Тип документа', Date as 'Дата', TotalSum as 'Сумма' FROM Documents", dgvDocuments);

            // В выборку добавлено поле p.ProductName
            LoadDataToGrid(@"SELECT p.ID, p.ProductName as 'Название товара', c.Name as 'Категория', s.Name as 'Поставщик', w.Name as 'Склад', p.Date as 'Дата поступления', p.Quantity as 'Количество' 
                             FROM Products p 
                             LEFT JOIN Categories c ON p.Category_ID = c.ID
                             LEFT JOIN Suppliers s ON p.Supplier_ID = s.ID
                             LEFT JOIN Warehouses w ON p.Warehouse_ID = w.ID ORDER BY p.ID DESC", dgvProducts);

            LoadDataToGrid(@"SELECT sa.ID, p.ProductName as 'Товар', w.Name as 'Склад', d.DocType as 'Документ', sa.Date as 'Дата', sa.Quantity as 'Количество', sa.Receiver as 'Получатель'
                             FROM StockAccounting sa
                             LEFT JOIN Products p ON sa.Product_ID = p.ID
                             LEFT JOIN Warehouses w ON sa.Warehouse_ID = w.ID
                             LEFT JOIN Documents d ON sa.Document_ID = d.ID ORDER BY sa.ID DESC", dgvStockAccounting);

            UpdateFormComboBoxes();
        }

        private void LoadDataToGrid(string query, DataGridView dgv) {
            try {
                using(var conn = new SqlConnection(ConnString)) {
                    SqlDataAdapter adapter = new SqlDataAdapter(query, conn);
                    DataTable dt = new DataTable();
                    adapter.Fill(dt);
                    dgv.DataSource = dt;
                }
            }
            catch(Exception ex) { MessageBox.Show($"Ошибка загрузки данных: {ex.Message}"); }
        }

        // Заполнение выпадающих списков из БД (динамически подтягивает KeyValuePair)
        private void UpdateFormComboBoxes() {
            FillComboBox("SELECT ID, Name FROM Categories ORDER BY Name", cbCategories);
            FillComboBox("SELECT ID, Name FROM Suppliers ORDER BY Name", cbSuppliers);
            FillComboBox("SELECT ID, Name FROM Warehouses ORDER BY Name", cbWarehouses);
        }

        private void FillComboBox(string query, ComboBox cb) {
            try {
                using(var conn = new SqlConnection(ConnString)) {
                    conn.Open();
                    using(var cmd = new SqlCommand(query, conn))
                    using(var reader = cmd.ExecuteReader()) {
                        var list = new List<KeyValuePair<int, string>>();
                        while(reader.Read()) {
                            list.Add(new KeyValuePair<int, string>((int)reader["ID"], reader["Name"].ToString()));
                        }
                        cb.DataSource = null;
                        cb.DisplayMember = "Value";
                        cb.ValueMember = "Key";
                        cb.DataSource = list;
                    }
                }
            }
            catch { }
        }

        // --- ПАНЕЛИ УПРАВЛЕНИЯ ---

        private Panel CreateProductsPanel() {
            Panel panel = new Panel { Height = 60, BackColor = Color.FromArgb(235, 240, 245) };

            Label lblName = new Label { Text = "Название:", Left = 10, Top = 22, Width = 65 };
            txtProdName.Left = 75; txtProdName.Top = 18; txtProdName.Width = 120;

            Label lblCat = new Label { Text = "Категория:", Left = 205, Top = 22, Width = 65 };
            cbCategories.Left = 275; cbCategories.Top = 18; cbCategories.Width = 120;
            cbCategories.DropDownStyle = ComboBoxStyle.DropDownList;

            Label lblSup = new Label { Text = "Поставщик:", Left = 405, Top = 22, Width = 70 };
            cbSuppliers.Left = 480; cbSuppliers.Top = 18; cbSuppliers.Width = 120;
            cbSuppliers.DropDownStyle = ComboBoxStyle.DropDownList;

            Label lblWh = new Label { Text = "Склад:", Left = 610, Top = 22, Width = 45 };
            cbWarehouses.Left = 660; cbWarehouses.Top = 18; cbWarehouses.Width = 120;
            cbWarehouses.DropDownStyle = ComboBoxStyle.DropDownList;

            Label lblQty = new Label { Text = "Кол-во:", Left = 790, Top = 22, Width = 50 };
            numProductQty.Left = 845; numProductQty.Top = 18; numProductQty.Width = 70;
            numProductQty.Maximum = 999999;

            Button btnAdd = new Button { Text = "Добавить товар", Left = 930, Top = 15, Width = 130, BackColor = Color.LightGreen };
            btnAdd.Click += (s, e) => AddProduct();

            panel.Controls.AddRange(new Control[] { lblName, txtProdName, lblCat, cbCategories, lblSup, cbSuppliers, lblWh, cbWarehouses, lblQty, numProductQty, btnAdd });
            return panel;
        }

        private void AddProduct() {
            string pName = txtProdName.Text.Trim();
            if(string.IsNullOrEmpty(pName) || cbCategories.SelectedValue == null || cbSuppliers.SelectedValue == null || cbWarehouses.SelectedValue == null) {
                MessageBox.Show("Заполните название товара и выберите все параметры из списков!");
                return;
            }

            // Вытаскиваем ID выбранных элементов из ComboBox
            int catId = ((KeyValuePair<int, string>)cbCategories.SelectedItem).Key;
            int supId = ((KeyValuePair<int, string>)cbSuppliers.SelectedItem).Key;
            int whId = ((KeyValuePair<int, string>)cbWarehouses.SelectedItem).Key;

            // Запрос записывает ProductName, Category_ID, Supplier_ID, Warehouse_ID и Quantity
            ExecuteNonQuery("INSERT INTO Products (ProductName, Category_ID, Supplier_ID, Warehouse_ID, Quantity) VALUES (@p1, @p2, @p3, @p4, @p5)",
                pName, catId, supId, whId, (long)numProductQty.Value);

            txtProdName.Clear();
            numProductQty.Value = 0;
            RefreshAllData();
            MessageBox.Show("Товар успешно сохранен в базу данных!");
        }

        private Panel CreateCategoriesPanel() {
            Panel panel = new Panel { Height = 60, BackColor = Color.LightGray };
            TextBox txtName = new TextBox { Left = 10, Top = 20, Width = 150 };
            Button btnAdd = new Button { Text = "Добавить категорию", Left = 170, Top = 18, Width = 150 };
            btnAdd.Click += (s, e) => {
                ExecuteNonQuery("INSERT INTO Categories (Name) VALUES (@p1)", txtName.Text);
                txtName.Clear(); RefreshAllData();
            };
            panel.Controls.AddRange(new Control[] { txtName, btnAdd });
            return panel;
        }

        private Panel CreateSuppliersPanel() {
            Panel panel = new Panel { Height = 60, BackColor = Color.LightGray };
            TextBox txtName = new TextBox { Left = 10, Top = 20, Width = 120, Text = "Имя" };
            TextBox txtPhone = new TextBox { Left = 140, Top = 20, Width = 100, Text = "Телефон" };
            TextBox txtMail = new TextBox { Left = 250, Top = 20, Width = 100, Text = "Почта" };
            TextBox txtAddr = new TextBox { Left = 360, Top = 20, Width = 150, Text = "Адрес" };
            Button btnAdd = new Button { Text = "Добавить", Left = 520, Top = 18, Width = 100 };
            btnAdd.Click += (s, e) => {
                ExecuteNonQuery("INSERT INTO Suppliers (Name, Phone, Email, Address) VALUES (@p1, @p2, @p3, @p4)", txtName.Text, txtPhone.Text, txtMail.Text, txtAddr.Text);
                RefreshAllData();
            };
            panel.Controls.AddRange(new Control[] { txtName, txtPhone, txtMail, txtAddr, btnAdd });
            return panel;
        }

        private Panel CreateWarehousesPanel() {
            Panel panel = new Panel { Height = 60, BackColor = Color.LightGray };
            TextBox txtName = new TextBox { Left = 10, Top = 20, Width = 150, Text = "Название склада" };
            TextBox txtAddr = new TextBox { Left = 170, Top = 20, Width = 200, Text = "Адрес" };
            Button btnAdd = new Button { Text = "Добавить склад", Left = 380, Top = 18, Width = 120 };
            btnAdd.Click += (s, e) => {
                ExecuteNonQuery("INSERT INTO Warehouses (Name, Address) VALUES (@p1, @p2)", txtName.Text, txtAddr.Text);
                RefreshAllData();
            };
            panel.Controls.AddRange(new Control[] { txtName, txtAddr, btnAdd });
            return panel;
        }

        private Panel CreateDocumentsPanel() {
            Panel panel = new Panel { Height = 60, BackColor = Color.LightGray };
            TextBox txtType = new TextBox { Left = 10, Top = 20, Width = 150, Text = "Тип документа" };
            NumericUpDown numSum = new NumericUpDown { Left = 170, Top = 20, Width = 100, DecimalPlaces = 2, Maximum = 9999999 };
            Button btnAdd = new Button { Text = "Создать документ", Left = 280, Top = 18, Width = 140 };
            btnAdd.Click += (s, e) => {
                ExecuteNonQuery("INSERT INTO Documents (DocType, TotalSum) VALUES (@p1, @p2)", txtType.Text, numSum.Value);
                RefreshAllData();
            };
            panel.Controls.AddRange(new Control[] { txtType, numSum, btnAdd });
            return panel;
        }

        private Panel CreateStockPanel() {
            Panel panel = new Panel { Height = 60, BackColor = Color.LightGray };
            TextBox txtProdId = new TextBox { Left = 10, Top = 20, Width = 70, Text = "ID Тов." };
            TextBox txtWhId = new TextBox { Left = 90, Top = 20, Width = 70, Text = "ID Склада" };
            TextBox txtDocId = new TextBox { Left = 170, Top = 20, Width = 70, Text = "ID Док." };
            NumericUpDown numQty = new NumericUpDown { Left = 250, Top = 20, Width = 70, Minimum = 1 };
            TextBox txtReceiver = new TextBox { Left = 330, Top = 20, Width = 120, Text = "Получатель" };
            Button btnAdd = new Button { Text = "Учесть/Отгрузить", Left = 460, Top = 18, Width = 130, BackColor = Color.LightSalmon };

            btnAdd.Click += (s, e) => {
                ExecuteNonQuery("INSERT INTO StockAccounting (Product_ID, Warehouse_ID, Document_ID, Quantity, Receiver) VALUES (@p1, @p2, @p3, @p4, @p5)",
                    int.Parse(txtProdId.Text), int.Parse(txtWhId.Text), int.Parse(txtDocId.Text), (long)numQty.Value, txtReceiver.Text);
                RefreshAllData();
            };
            panel.Controls.AddRange(new Control[] { txtProdId, txtWhId, txtDocId, numQty, txtReceiver, btnAdd });
            return panel;
        }

        private void ExecuteNonQuery(string sql, params object[] args) {
            try {
                using(var conn = new SqlConnection(ConnString)) {
                    conn.Open();
                    using(var cmd = new SqlCommand(sql, conn)) {
                        for(int i = 0; i < args.Length; i++) {
                            cmd.Parameters.AddWithValue($"@p{i + 1}", args[i]);
                        }
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch(Exception ex) { MessageBox.Show($"Ошибка выполнения операции: {ex.Message}"); }
        }
    }
}
