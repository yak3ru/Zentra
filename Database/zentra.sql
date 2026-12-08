-- MySQL dump 10.13  Distrib 26.7.0, for macos15 (arm64)
--
-- Host: localhost    Database: zentra
-- ------------------------------------------------------
-- Server version	26.7.0

/*!40101 SET @OLD_CHARACTER_SET_CLIENT=@@CHARACTER_SET_CLIENT */;
/*!40101 SET @OLD_CHARACTER_SET_RESULTS=@@CHARACTER_SET_RESULTS */;
/*!40101 SET @OLD_COLLATION_CONNECTION=@@COLLATION_CONNECTION */;
/*!50503 SET NAMES utf8mb4 */;
/*!40103 SET @OLD_TIME_ZONE=@@TIME_ZONE */;
/*!40103 SET TIME_ZONE='+00:00' */;
/*!40014 SET @OLD_UNIQUE_CHECKS=@@UNIQUE_CHECKS, UNIQUE_CHECKS=0 */;
/*!40014 SET @OLD_FOREIGN_KEY_CHECKS=@@FOREIGN_KEY_CHECKS, FOREIGN_KEY_CHECKS=0 */;
/*!40101 SET @OLD_SQL_MODE=@@SQL_MODE, SQL_MODE='NO_AUTO_VALUE_ON_ZERO' */;
/*!40111 SET @OLD_SQL_NOTES=@@SQL_NOTES, SQL_NOTES=0 */;

--
-- Current Database: `zentra`
--

CREATE DATABASE /*!32312 IF NOT EXISTS*/ `zentra` /*!40100 DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci */ /*!80016 DEFAULT ENCRYPTION='N' */;

USE `zentra`;

--
-- Table structure for table `AuditRecords`
--

DROP TABLE IF EXISTS `AuditRecords`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `AuditRecords` (
  `AuditRecordId` int NOT NULL AUTO_INCREMENT,
  `ActorUserId` int NOT NULL,
  `Action` varchar(80) NOT NULL,
  `Target` varchar(200) NOT NULL,
  `Detail` varchar(1000) NOT NULL,
  `OccurredAtUtc` datetime(6) NOT NULL,
  PRIMARY KEY (`AuditRecordId`),
  KEY `FK_Audit_Actor` (`ActorUserId`),
  KEY `IX_Audit_Date` (`OccurredAtUtc`),
  CONSTRAINT `FK_Audit_Actor` FOREIGN KEY (`ActorUserId`) REFERENCES `Users` (`UserId`) ON DELETE RESTRICT
) ENGINE=InnoDB AUTO_INCREMENT=22 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `AuditRecords`
--

LOCK TABLES `AuditRecords` WRITE;
/*!40000 ALTER TABLE `AuditRecords` DISABLE KEYS */;
INSERT INTO `AuditRecords` VALUES (1,1,'Password changed','ADM001','Account holder changed password.','2026-12-01 16:44:35.315008'),(2,1,'Department created','IT','Manager ID: Unassigned; active: True.','2026-12-02 05:19:40.164075'),(3,1,'Department created','Sales','Manager ID: Unassigned; active: True.','2026-12-02 05:19:57.371032'),(4,1,'Department created','Operations/Productions','Manager ID: Unassigned; active: True.','2026-12-02 05:20:13.873760'),(5,1,'Department created','Quality Assurance','Manager ID: Unassigned; active: True.','2026-12-02 05:20:26.484232'),(6,1,'Department created','HR','Manager ID: Unassigned; active: True.','2026-12-02 05:20:39.497164'),(7,1,'Department created','Maintenance','Manager ID: Unassigned; active: True.','2026-12-02 05:20:49.438818'),(8,1,'Account created','MGR001','Role: Manager; active: True.','2026-12-02 05:24:13.128267'),(9,1,'Employee created','EMP001','Department ID 1; status Active.','2026-12-02 05:26:24.197225'),(10,1,'Department created','Finance and Accounting','Manager ID: Unassigned; active: True.','2026-12-02 05:28:48.189097'),(11,1,'Department created','Logistics and Warehouse','Manager ID: Unassigned; active: True.','2026-12-02 05:28:59.545045'),(12,1,'Department created','Procurement','Manager ID: Unassigned; active: True.','2026-12-02 05:29:10.660059'),(13,1,'Department created','Engineering','Manager ID: Unassigned; active: True.','2026-12-02 05:29:21.840389'),(14,1,'Department created','Health and Safety','Manager ID: Unassigned; active: True.','2026-12-02 05:29:31.236756'),(15,1,'Department updated','IT','Manager ID: 2; active: True.','2026-12-02 05:29:56.461773'),(16,1,'Password reset','EMP001','Temporary password assigned; existing sessions revoked. No password stored in audit.','2026-12-07 12:37:03.413342'),(17,1,'Password reset','MGR001','Temporary password assigned; existing sessions revoked. No password stored in audit.','2026-12-07 12:37:25.089569'),(18,3,'Password changed','EMP001','Account holder changed password.','2026-12-07 12:38:18.283363'),(19,2,'Password changed','MGR001','Account holder changed password.','2026-12-07 12:50:58.225099'),(20,1,'Password reset','EMP001','Temporary password assigned; existing sessions revoked. No password stored in audit.','2026-12-07 13:47:31.143930'),(21,3,'Password changed','EMP001','Account holder changed password.','2026-12-07 13:47:57.927073');
/*!40000 ALTER TABLE `AuditRecords` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `Departments`
--

DROP TABLE IF EXISTS `Departments`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `Departments` (
  `DepartmentId` int NOT NULL AUTO_INCREMENT,
  `Name` varchar(100) NOT NULL,
  `ManagerUserId` int DEFAULT NULL,
  `IsActive` tinyint(1) NOT NULL DEFAULT '1',
  PRIMARY KEY (`DepartmentId`),
  UNIQUE KEY `Name` (`Name`),
  KEY `FK_Department_Manager` (`ManagerUserId`),
  CONSTRAINT `FK_Department_Manager` FOREIGN KEY (`ManagerUserId`) REFERENCES `Users` (`UserId`) ON DELETE RESTRICT
) ENGINE=InnoDB AUTO_INCREMENT=12 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `Departments`
--

LOCK TABLES `Departments` WRITE;
/*!40000 ALTER TABLE `Departments` DISABLE KEYS */;
INSERT INTO `Departments` VALUES (1,'IT',2,1),(2,'Sales',NULL,1),(3,'Operations/Productions',NULL,1),(4,'Quality Assurance',NULL,1),(5,'HR',NULL,1),(6,'Maintenance',NULL,1),(7,'Finance and Accounting',NULL,1),(8,'Logistics and Warehouse',NULL,1),(9,'Procurement',NULL,1),(10,'Engineering',NULL,1),(11,'Health and Safety',NULL,1);
/*!40000 ALTER TABLE `Departments` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `Employees`
--

DROP TABLE IF EXISTS `Employees`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `Employees` (
  `EmployeeId` int NOT NULL AUTO_INCREMENT,
  `UserId` int NOT NULL,
  `DepartmentId` int NOT NULL,
  `FirstName` varchar(80) NOT NULL,
  `LastName` varchar(80) NOT NULL,
  `DateHired` date NOT NULL,
  `DateOfBirth` date DEFAULT NULL,
  `Sex` varchar(30) DEFAULT NULL,
  `EmploymentStatus` varchar(20) NOT NULL DEFAULT 'Active',
  PRIMARY KEY (`EmployeeId`),
  UNIQUE KEY `UserId` (`UserId`),
  KEY `IX_Employees_Department` (`DepartmentId`),
  CONSTRAINT `FK_Employees_Department` FOREIGN KEY (`DepartmentId`) REFERENCES `Departments` (`DepartmentId`) ON DELETE RESTRICT,
  CONSTRAINT `FK_Employees_User` FOREIGN KEY (`UserId`) REFERENCES `Users` (`UserId`) ON DELETE RESTRICT,
  CONSTRAINT `CK_Employees_Status` CHECK ((`EmploymentStatus` in (_utf8mb4'Active',_utf8mb4'Inactive')))
) ENGINE=InnoDB AUTO_INCREMENT=2 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `Employees`
--

LOCK TABLES `Employees` WRITE;
/*!40000 ALTER TABLE `Employees` DISABLE KEYS */;
INSERT INTO `Employees` VALUES (1,3,1,'Jhon Carlo','Mabanag','2026-12-02',NULL,'Gay','Active');
/*!40000 ALTER TABLE `Employees` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `LeaveBalances`
--

DROP TABLE IF EXISTS `LeaveBalances`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `LeaveBalances` (
  `LeaveBalanceId` int NOT NULL AUTO_INCREMENT,
  `EmployeeId` int NOT NULL,
  `LeaveTypeId` int NOT NULL,
  `LeaveYear` smallint NOT NULL,
  `EntitlementDays` decimal(6,2) NOT NULL,
  `AdjustmentDays` decimal(6,2) NOT NULL DEFAULT '0.00',
  `UsedDays` decimal(6,2) NOT NULL DEFAULT '0.00',
  `Version` int NOT NULL DEFAULT '1',
  PRIMARY KEY (`LeaveBalanceId`),
  UNIQUE KEY `UQ_LeaveBalances` (`EmployeeId`,`LeaveTypeId`,`LeaveYear`),
  KEY `FK_Balance_Type` (`LeaveTypeId`),
  CONSTRAINT `FK_Balance_Employee` FOREIGN KEY (`EmployeeId`) REFERENCES `Employees` (`EmployeeId`) ON DELETE RESTRICT,
  CONSTRAINT `FK_Balance_Type` FOREIGN KEY (`LeaveTypeId`) REFERENCES `LeaveTypes` (`LeaveTypeId`) ON DELETE RESTRICT,
  CONSTRAINT `CK_Balance_Amounts` CHECK (((`EntitlementDays` >= 0) and (`UsedDays` >= 0) and (((`EntitlementDays` + `AdjustmentDays`) - `UsedDays`) between 0 and 9999.99))),
  CONSTRAINT `CK_Balance_Year` CHECK ((`LeaveYear` between 1900 and 2100))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `LeaveBalances`
--

LOCK TABLES `LeaveBalances` WRITE;
/*!40000 ALTER TABLE `LeaveBalances` DISABLE KEYS */;
/*!40000 ALTER TABLE `LeaveBalances` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `LeaveRequests`
--

DROP TABLE IF EXISTS `LeaveRequests`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `LeaveRequests` (
  `RequestId` int NOT NULL,
  `LeaveTypeId` int NOT NULL,
  `StartDate` date NOT NULL,
  `EndDate` date NOT NULL,
  `ChargeableDays` decimal(6,2) NOT NULL,
  PRIMARY KEY (`RequestId`),
  KEY `FK_Leave_Type` (`LeaveTypeId`),
  CONSTRAINT `FK_Leave_Request` FOREIGN KEY (`RequestId`) REFERENCES `Requests` (`RequestId`) ON DELETE RESTRICT,
  CONSTRAINT `FK_Leave_Type` FOREIGN KEY (`LeaveTypeId`) REFERENCES `LeaveTypes` (`LeaveTypeId`) ON DELETE RESTRICT,
  CONSTRAINT `CK_Leave_Dates` CHECK (((`EndDate` >= `StartDate`) and (`ChargeableDays` > 0) and (year(`StartDate`) = year(`EndDate`))))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `LeaveRequests`
--

LOCK TABLES `LeaveRequests` WRITE;
/*!40000 ALTER TABLE `LeaveRequests` DISABLE KEYS */;
/*!40000 ALTER TABLE `LeaveRequests` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `LeaveTypes`
--

DROP TABLE IF EXISTS `LeaveTypes`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `LeaveTypes` (
  `LeaveTypeId` int NOT NULL AUTO_INCREMENT,
  `Name` varchar(80) NOT NULL,
  `Description` varchar(255) DEFAULT NULL,
  `IsBalanceLimited` tinyint(1) NOT NULL DEFAULT '1',
  `IsActive` tinyint(1) NOT NULL DEFAULT '1',
  PRIMARY KEY (`LeaveTypeId`),
  UNIQUE KEY `Name` (`Name`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `LeaveTypes`
--

LOCK TABLES `LeaveTypes` WRITE;
/*!40000 ALTER TABLE `LeaveTypes` DISABLE KEYS */;
/*!40000 ALTER TABLE `LeaveTypes` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `OvertimeRequests`
--

DROP TABLE IF EXISTS `OvertimeRequests`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `OvertimeRequests` (
  `RequestId` int NOT NULL,
  `WorkDate` date NOT NULL,
  `StartTime` time NOT NULL,
  `EndTime` time NOT NULL,
  `DurationMinutes` int NOT NULL,
  PRIMARY KEY (`RequestId`),
  CONSTRAINT `FK_Overtime_Request` FOREIGN KEY (`RequestId`) REFERENCES `Requests` (`RequestId`) ON DELETE RESTRICT,
  CONSTRAINT `CK_Overtime_Times` CHECK (((`StartTime` >= _utf8mb4'00:00:00') and (`EndTime` < _utf8mb4'24:00:00') and (`EndTime` > `StartTime`) and (`DurationMinutes` > 0)))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `OvertimeRequests`
--

LOCK TABLES `OvertimeRequests` WRITE;
/*!40000 ALTER TABLE `OvertimeRequests` DISABLE KEYS */;
/*!40000 ALTER TABLE `OvertimeRequests` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `RequestHistory`
--

DROP TABLE IF EXISTS `RequestHistory`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `RequestHistory` (
  `HistoryId` int NOT NULL AUTO_INCREMENT,
  `RequestId` int NOT NULL,
  `ActorUserId` int NOT NULL,
  `Action` varchar(20) NOT NULL,
  `FromStatus` varchar(20) DEFAULT NULL,
  `ToStatus` varchar(20) NOT NULL,
  `Comment` varchar(500) DEFAULT NULL,
  `OccurredAtUtc` datetime(6) NOT NULL,
  PRIMARY KEY (`HistoryId`),
  KEY `FK_History_Actor` (`ActorUserId`),
  KEY `IX_History_Request_Date` (`RequestId`,`OccurredAtUtc`),
  CONSTRAINT `FK_History_Actor` FOREIGN KEY (`ActorUserId`) REFERENCES `Users` (`UserId`) ON DELETE RESTRICT,
  CONSTRAINT `FK_History_Request` FOREIGN KEY (`RequestId`) REFERENCES `Requests` (`RequestId`) ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `RequestHistory`
--

LOCK TABLES `RequestHistory` WRITE;
/*!40000 ALTER TABLE `RequestHistory` DISABLE KEYS */;
/*!40000 ALTER TABLE `RequestHistory` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `Requests`
--

DROP TABLE IF EXISTS `Requests`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `Requests` (
  `RequestId` int NOT NULL AUTO_INCREMENT,
  `EmployeeId` int NOT NULL,
  `RequestType` varchar(20) NOT NULL,
  `Reason` varchar(500) NOT NULL,
  `Status` varchar(20) NOT NULL DEFAULT 'Pending',
  `SubmittedAtUtc` datetime(6) NOT NULL,
  `UpdatedAtUtc` datetime(6) NOT NULL,
  `ReviewerUserId` int DEFAULT NULL,
  `DecidedAtUtc` datetime(6) DEFAULT NULL,
  `DecisionReason` varchar(500) DEFAULT NULL,
  `Version` int NOT NULL DEFAULT '1',
  PRIMARY KEY (`RequestId`),
  KEY `FK_Requests_Reviewer` (`ReviewerUserId`),
  KEY `IX_Requests_Employee_Status_Date` (`EmployeeId`,`Status`,`SubmittedAtUtc`),
  KEY `IX_Requests_Status_Date` (`Status`,`SubmittedAtUtc`),
  CONSTRAINT `FK_Requests_Employee` FOREIGN KEY (`EmployeeId`) REFERENCES `Employees` (`EmployeeId`) ON DELETE RESTRICT,
  CONSTRAINT `FK_Requests_Reviewer` FOREIGN KEY (`ReviewerUserId`) REFERENCES `Users` (`UserId`) ON DELETE RESTRICT,
  CONSTRAINT `CK_Requests_Decision` CHECK ((((`Status` in (_utf8mb4'Approved',_utf8mb4'Rejected')) and (`ReviewerUserId` is not null) and (`DecidedAtUtc` is not null)) or ((`Status` in (_utf8mb4'Pending',_utf8mb4'Cancelled')) and (`ReviewerUserId` is null) and (`DecidedAtUtc` is null)))),
  CONSTRAINT `CK_Requests_Rejection` CHECK (((`Status` <> _utf8mb4'Rejected') or ((`DecisionReason` is not null) and (char_length(trim(`DecisionReason`)) > 0)))),
  CONSTRAINT `CK_Requests_Status` CHECK ((`Status` in (_utf8mb4'Pending',_utf8mb4'Approved',_utf8mb4'Rejected',_utf8mb4'Cancelled'))),
  CONSTRAINT `CK_Requests_Type` CHECK ((`RequestType` in (_utf8mb4'Leave',_utf8mb4'Overtime',_utf8mb4'Undertime')))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `Requests`
--

LOCK TABLES `Requests` WRITE;
/*!40000 ALTER TABLE `Requests` DISABLE KEYS */;
/*!40000 ALTER TABLE `Requests` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `SystemLocks`
--

DROP TABLE IF EXISTS `SystemLocks`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `SystemLocks` (
  `LockId` int NOT NULL,
  `Revision` bigint NOT NULL DEFAULT '0',
  PRIMARY KEY (`LockId`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `SystemLocks`
--

LOCK TABLES `SystemLocks` WRITE;
/*!40000 ALTER TABLE `SystemLocks` DISABLE KEYS */;
INSERT INTO `SystemLocks` VALUES (1,50);
/*!40000 ALTER TABLE `SystemLocks` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `UndertimeRequests`
--

DROP TABLE IF EXISTS `UndertimeRequests`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `UndertimeRequests` (
  `RequestId` int NOT NULL,
  `WorkDate` date NOT NULL,
  `RequestedDeparture` time NOT NULL,
  `ScheduledEnd` time NOT NULL,
  `DurationMinutes` int NOT NULL,
  PRIMARY KEY (`RequestId`),
  CONSTRAINT `FK_Undertime_Request` FOREIGN KEY (`RequestId`) REFERENCES `Requests` (`RequestId`) ON DELETE RESTRICT,
  CONSTRAINT `CK_Undertime_Times` CHECK (((`RequestedDeparture` >= _utf8mb4'00:00:00') and (`ScheduledEnd` < _utf8mb4'24:00:00') and (`ScheduledEnd` > `RequestedDeparture`) and (`DurationMinutes` > 0)))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `UndertimeRequests`
--

LOCK TABLES `UndertimeRequests` WRITE;
/*!40000 ALTER TABLE `UndertimeRequests` DISABLE KEYS */;
/*!40000 ALTER TABLE `UndertimeRequests` ENABLE KEYS */;
UNLOCK TABLES;

--
-- Table structure for table `Users`
--

DROP TABLE IF EXISTS `Users`;
/*!40101 SET @saved_cs_client     = @@character_set_client */;
/*!50503 SET character_set_client = utf8mb4 */;
CREATE TABLE `Users` (
  `UserId` int NOT NULL AUTO_INCREMENT,
  `PersonnelId` varchar(30) NOT NULL,
  `DisplayName` varchar(160) NOT NULL,
  `PasswordHash` varchar(512) NOT NULL,
  `Role` varchar(20) NOT NULL,
  `IsActive` tinyint(1) NOT NULL DEFAULT '1',
  `MustChangePassword` tinyint(1) NOT NULL DEFAULT '0',
  `SecurityStamp` varchar(64) NOT NULL,
  `CreatedAtUtc` datetime(6) NOT NULL,
  `FailedLoginCount` int NOT NULL DEFAULT '0',
  `LockoutUntilUtc` datetime(6) DEFAULT NULL,
  PRIMARY KEY (`UserId`),
  UNIQUE KEY `PersonnelId` (`PersonnelId`),
  CONSTRAINT `CK_Users_Failures` CHECK ((`FailedLoginCount` >= 0)),
  CONSTRAINT `CK_Users_Role` CHECK ((`Role` in (_utf8mb4'Employee',_utf8mb4'Manager',_utf8mb4'Admin')))
) ENGINE=InnoDB AUTO_INCREMENT=4 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci;
/*!40101 SET character_set_client = @saved_cs_client */;

--
-- Dumping data for table `Users`
--

LOCK TABLES `Users` WRITE;
/*!40000 ALTER TABLE `Users` DISABLE KEYS */;
INSERT INTO `Users` VALUES (1,'ADM001','Administrator','AQAAAAIAAYagAAAAEG9ZavZp/6DsAKX1dJckj5S4lbLB8HF+yjgN1CH6NERXV8zJezBvF0pHg7tI9gWknA==','Admin',1,0,'76f49bec5ac24d479f880ec9e5f799c1','2026-12-01 16:43:05.002562',0,NULL),(2,'MGR001','Roshley Su','AQAAAAIAAYagAAAAEL0QRvs/88iS/81o9eEyfwTl8ooEhg6FJ2c4F8jzgdrK2omSaa3b9mS6vL58T9UpYw==','Manager',1,0,'d2029b91d62c40b891e1a0cf67a784c1','2026-12-02 05:24:13.076634',0,NULL),(3,'EMP001','Jhon Carlo Mabanag','AQAAAAIAAYagAAAAECy43SLM0bDGIGGcjuGbRSKPFm95myJ4fXY+YsGuINAdJO2O6YPVtcGL0Xn0r0XC0Q==','Employee',1,0,'1627a045806045c38da395c128274c94','2026-12-02 05:26:24.143710',0,NULL);
/*!40000 ALTER TABLE `Users` ENABLE KEYS */;
UNLOCK TABLES;
/*!40103 SET TIME_ZONE=@OLD_TIME_ZONE */;

/*!40101 SET SQL_MODE=@OLD_SQL_MODE */;
/*!40014 SET FOREIGN_KEY_CHECKS=@OLD_FOREIGN_KEY_CHECKS */;
/*!40014 SET UNIQUE_CHECKS=@OLD_UNIQUE_CHECKS */;
/*!40101 SET CHARACTER_SET_CLIENT=@OLD_CHARACTER_SET_CLIENT */;
/*!40101 SET CHARACTER_SET_RESULTS=@OLD_CHARACTER_SET_RESULTS */;
/*!40101 SET COLLATION_CONNECTION=@OLD_COLLATION_CONNECTION */;
/*!40111 SET SQL_NOTES=@OLD_SQL_NOTES */;

-- Dump completed on 2026-12-08 13:50:36
