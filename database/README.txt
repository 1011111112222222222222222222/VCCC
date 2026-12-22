Put your SQL Server script here (vcc_db.sql – the T-SQL file you attached) and run it in SSMS / sqlcmd:

    sqlcmd -S localhost -U sa -P "<password>" -i vcc_db.sql

The API maps onto those tables as they are (camelCase column names), it does NOT run migrations.
